using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using Devlane.Application.Auth;
using Devlane.Application.Common;
using Devlane.Application.Common.Interfaces;
using Devlane.Application.Users;
using Devlane.Domain.Users;

namespace Devlane.Application.Instance;

/// <summary>Port of the account parts of auth.Service and service.AccountService (additive to AuthService).</summary>
public sealed class InstanceAccountService(IUserStore users, ISessionStore sessions, IAccountStore accounts, AppConfig cfg, IPasswordHasher hasher)
{
    private const string DefaultMagicCodeHmacKey = "devlane-insecure-magic-code-hmac-key-change-in-production";
    private static readonly TimeSpan EmailCodeTtl = TimeSpan.FromMinutes(15);
    private const int MaxEmailChangeAttempts = 5;

    public const string WeakMessage =
        "Password must contain at least 8 characters, one uppercase, one lowercase, one digit, and one special character.";

    /// <summary>Port of auth.ValidatePasswordStrength (length counted in bytes, like Go).</summary>
    public static bool IsStrongPassword(string pw)
    {
        if (Encoding.UTF8.GetByteCount(pw) < 8)
        {
            return false;
        }
        bool up = false, lo = false, di = false, sp = false;
        foreach (var rune in pw.EnumerateRunes())
        {
            var c = rune.Value;
            if (c is >= 'A' and <= 'Z')
            {
                up = true;
            }
            else if (c is >= 'a' and <= 'z')
            {
                lo = true;
            }
            else if (c is >= '0' and <= '9')
            {
                di = true;
            }
            else
            {
                sp = true;
            }
        }
        return up && lo && di && sp;
    }

    /// <summary>Port of auth.GeneratePassword: 16 chars incl. upper, lower, digit and special.</summary>
    public static string GeneratePassword()
    {
        const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ", lower = "abcdefghijkmnopqrstuvwxyz", digits = "23456789", special = "!@#$%^&*-_=+";
        const string all = upper + lower + digits + special;
        var chars = new List<char>();
        foreach (var set in new[] { upper, lower, digits, special })
        {
            chars.Add(set[RandomNumberGenerator.GetInt32(set.Length)]);
        }
        while (chars.Count < 16)
        {
            chars.Add(all[RandomNumberGenerator.GetInt32(all.Length)]);
        }
        for (var i = chars.Count - 1; i > 0; i--)
        {
            var j = RandomNumberGenerator.GetInt32(i + 1);
            (chars[i], chars[j]) = (chars[j], chars[i]);
        }
        return new string([.. chars]);
    }

    /// <summary>Kiểm tra chuỗi có phải địa chỉ email hợp lệ hay không.</summary>
    public static bool IsValidEmail(string? s)
    {
        if (string.IsNullOrWhiteSpace(s))
        {
            return false;
        }
        s = s.Trim();
        if (!MailAddress.TryCreate(s, out var a) || a.Address != s || a.DisplayName != "")
        {
            return false;
        }
        var host = a.Host;
        return host.Length > 0 && !s.Contains(' ');
    }

    /// <summary>Creates an active user (Go: AdminCreateUser / SignUp, without a session).</summary>
    public async Task<User> CreateUserAsync(string email, string? first, string? last, string password, CancellationToken ct)
    {
        if (!IsStrongPassword(password))
        {
            throw new PasswordTooWeakException();
        }
        email = email.Trim().ToLowerInvariant();
        if (await users.GetByEmailAsync(email, ct) is not null)
        {
            throw new EmailTakenException();
        }
        var username = email;
        var at = email.IndexOf('@');
        if (at > 0)
        {
            username = email[..at].Replace('.', '_');
        }
        if (await accounts.UsernameExistsAsync(username, ct))
        {
            username = email;
        }
        var hash = hasher.Hash(password);
        var display = $"{first} {last}".Trim();
        if (display == "")
        {
            display = username;
        }
        try
        {
            var id = await accounts.CreateUserAsync(username, email, hash, first, last, display, false, ct);
            return (await users.GetByIdAsync(id, ct))!;
        }
        catch (DuplicateUserException)
        {
            throw new EmailTakenException();
        }
    }

    /// <summary>Tạo khoá phiên ngẫu nhiên và mở phiên đăng nhập cho người dùng.</summary>
    public async Task<string> StartSessionAsync(Guid userId, CancellationToken ct)
    {
        var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(20)).ToLowerInvariant();
        await sessions.CreateAsync(key, userId, ct);
        return key;
    }

    /// <summary>Đặt lại mật khẩu cho người dùng sau khi kiểm tra độ mạnh.</summary>
    public async Task ResetPasswordAsync(Guid userId, string newPassword, CancellationToken ct)
    {
        if (!IsStrongPassword(newPassword))
        {
            throw new PasswordTooWeakException();
        }
        var u = await users.GetByIdAsync(userId, ct) ?? throw new AccountNotFoundException();
        u.Password = hasher.Hash(newPassword);
        u.IsPasswordAutoset = false;
        await accounts.UpdateUserAsync(u, ct);
        await accounts.DeleteSessionsByUserAsync(userId, null, ct);
    }

    /// <summary>Returns false when the current password is wrong.</summary>
    public async Task<bool> ChangePasswordAsync(Guid userId, string current, string next, string keepKey, CancellationToken ct)
    {
        if (!IsStrongPassword(next))
        {
            throw new PasswordTooWeakException();
        }
        var u = await users.GetByIdAsync(userId, ct);
        if (u is null || !hasher.Verify(current, u.Password))
        {
            return false;
        }
        u.Password = hasher.Hash(next);
        await accounts.UpdateUserAsync(u, ct);
        await accounts.DeleteSessionsByUserAsync(userId, keepKey, ct);
        return true;
    }

    /// <summary>Đặt mật khẩu lần đầu cho tài khoản đang dùng mật khẩu tự sinh.</summary>
    public async Task SetPasswordAsync(Guid userId, string next, string keepKey, CancellationToken ct)
    {
        if (!IsStrongPassword(next))
        {
            throw new PasswordTooWeakException();
        }
        var u = await users.GetByIdAsync(userId, ct) ?? throw new AccountNotFoundException();
        if (!u.IsPasswordAutoset)
        {
            throw new PasswordAlreadySetException();
        }
        u.Password = hasher.Hash(next);
        u.IsPasswordAutoset = false;
        await accounts.UpdateUserAsync(u, ct);
        await accounts.DeleteSessionsByUserAsync(userId, keepKey, ct);
    }

    /// <summary>Lưu thay đổi hồ sơ người dùng.</summary>
    public Task UpdateProfileAsync(User u, CancellationToken ct) => accounts.UpdateUserAsync(u, ct);

    /// <summary>Vô hiệu hoá tài khoản và xoá các phiên đăng nhập.</summary>
    public async Task DeactivateAsync(Guid userId, CancellationToken ct)
    {
        var u = await users.GetByIdAsync(userId, ct) ?? throw new AccountNotFoundException();
        if (u.IsActive)
        {
            u.IsActive = false;
            await accounts.UpdateUserAsync(u, ct);
        }
        await accounts.DeleteSessionsByUserAsync(userId, null, ct);
    }

    // ---- email change ----
    /// <summary>Tạo yêu cầu đổi email và gửi mã xác nhận tới địa chỉ mới.</summary>
    public async Task<string> RequestEmailChangeAsync(Guid userId, string newEmail, CancellationToken ct)
    {
        var email = newEmail.Trim().ToLowerInvariant();
        var u = await users.GetByIdAsync(userId, ct) ?? throw new AccountNotFoundException();
        if (u.Email is not null && string.Equals(u.Email.Trim(), email, StringComparison.OrdinalIgnoreCase))
        {
            throw new EmailChangeException("that is already your email address", true);
        }
        if (await users.GetByEmailAsync(email, ct) is not null)
        {
            throw new EmailChangeException("that email address is already in use", true);
        }
        var code = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6");
        await accounts.UpsertEmailChangeAsync(userId, email, HashCode(userId, email, code), DateTime.UtcNow.Add(EmailCodeTtl), ct);
        return code;
    }

    /// <summary>Returns the new email, or throws EmailChangeException (conflict=false means invalid/expired code).</summary>
    public async Task<string> ConfirmEmailChangeAsync(Guid userId, string code, CancellationToken ct)
    {
        var req = await accounts.GetEmailChangeAsync(userId, ct) ?? throw new EmailChangeException("invalid or expired code", false);
        if (DateTime.UtcNow > req.ExpiresAt || req.Attempts >= MaxEmailChangeAttempts)
        {
            await accounts.DeleteEmailChangeAsync(userId, ct);
            throw new EmailChangeException("invalid or expired code", false);
        }
        var want = HashCode(userId, req.NewEmail, code);
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(req.CodeHash), Encoding.UTF8.GetBytes(want)))
        {
            var n = await accounts.IncrementEmailChangeAttemptsAsync(userId, ct);
            if (n >= MaxEmailChangeAttempts)
            {
                await accounts.DeleteEmailChangeAsync(userId, ct);
            }
            throw new EmailChangeException("invalid or expired code", false);
        }
        var existing = await users.GetByEmailAsync(req.NewEmail, ct);
        if (existing is not null && existing.Id != userId)
        {
            await accounts.DeleteEmailChangeAsync(userId, ct);
            throw new EmailChangeException("that email address is already in use", true);
        }
        var u = await users.GetByIdAsync(userId, ct) ?? throw new AccountNotFoundException();
        u.Email = req.NewEmail;
        try
        {
            await accounts.UpdateUserAsync(u, ct);
        }
        catch (DuplicateUserException)
        {
            throw new EmailChangeException("that email address is already in use", true);
        }
        await accounts.DeleteEmailChangeAsync(userId, ct);
        return req.NewEmail;
    }

    /// <summary>Tạo HMAC của mã xác nhận, gắn với người dùng và email.</summary>
    private string HashCode(Guid userId, string email, string code)
    {
        var key = string.IsNullOrWhiteSpace(cfg.MagicCodeSecret) ? DefaultMagicCodeHmacKey : cfg.MagicCodeSecret.Trim();
        using var mac = new HMACSHA256(Encoding.UTF8.GetBytes(key));
        var data = Encoding.UTF8.GetBytes($"{userId}\0{email.Trim().ToLowerInvariant()}\0{code.Trim()}");
        return Convert.ToHexString(mac.ComputeHash(data)).ToLowerInvariant();
    }
}
