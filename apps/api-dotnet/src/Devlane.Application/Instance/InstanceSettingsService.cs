using System.Text.Json.Nodes;
using Devlane.Application.Common.Security;

namespace Devlane.Application.Instance;

public sealed class InstanceSettingsService(IInstanceSettingStore store, IInstanceAdminStore admins) : IInstanceSettings
{
    public static readonly string[] SectionKeys = ["general", "email", "auth", "oauth", "ai", "image", "github_app"];

    private static readonly Dictionary<string, string[]> SecretKeys = new()
    {
        ["email"] = ["password"],
        ["oauth"] = ["google_client_secret", "github_client_secret", "gitlab_client_secret"],
        ["ai"] = ["api_key"],
        ["image"] = ["unsplash_access_key"],
        ["github_app"] = ["private_key", "client_secret", "webhook_secret"],
    };

    public event Func<string, Task>? SectionUpdated;

    /// <inheritdoc />
    public Task<JsonObject?> GetAsync(string key, CancellationToken ct = default) => store.GetAsync(key, ct);

    /// <inheritdoc />
    public async Task<JsonObject> GetDecryptedAsync(string key, CancellationToken ct = default)
    {
        var raw = await store.GetAsync(key, ct);
        return raw is null ? Defaults(key) : DecryptSecrets(key, raw);
    }

    /// <inheritdoc />
    public Task<bool> IsAdminAsync(Guid userId, CancellationToken ct = default) => admins.IsAdminAsync(userId, ct);

    /// <inheritdoc />
    public async Task<bool> OnlyAdminCanCreateWorkspaceAsync(CancellationToken ct = default)
    {
        var g = await store.GetAsync("general", ct);
        return g?["only_admin_can_create_workspace"] is JsonValue v && v.TryGetValue<bool>(out var b) && b;
    }

    /// <inheritdoc />
    public async Task<bool> IsSmtpConfiguredAsync(CancellationToken ct = default)
    {
        var e = await store.GetAsync("email", ct);
        return e?["host"] is JsonValue v && v.TryGetValue<string>(out var h) && !string.IsNullOrWhiteSpace(h);
    }

    /// <summary>Lấy toàn bộ cài đặt instance với các bí mật đã giải mã.</summary>
    public async Task<Dictionary<string, JsonObject>> GetAllDecryptedAsync(CancellationToken ct = default)
    {
        var all = await store.GetAllAsync(ct);
        var o = new Dictionary<string, JsonObject>();
        foreach (var (k, v) in all)
        {
            o[k] = DecryptSecrets(k, v);
        }
        foreach (var k in SectionKeys)
        {
            if (!o.ContainsKey(k))
            {
                o[k] = Defaults(k);
            }
        }
        return o;
    }

    /// <summary>Giải mã các trường bí mật trong một nhóm cài đặt.</summary>
    public static JsonObject DecryptSecrets(string section, JsonObject m)
    {
        var o = (JsonObject)m.DeepClone();
        if (!SecretKeys.TryGetValue(section, out var keys))
        {
            return o;
        }
        foreach (var sk in keys)
        {
            if (o[sk] is JsonValue v && v.TryGetValue<string>(out var s))
            {
                o[sk] = DecryptOrEmpty(s);
            }
        }
        return o;
    }

    /// <summary>Giải mã một chuỗi, trả về rỗng nếu thất bại.</summary>
    public static string DecryptOrEmpty(string v)
    {
        try
        {
            return InstanceCrypto.Decrypt(v);
        }
        catch
        {
            return "";
        }
    }

    /// <summary>Trả về giá trị mặc định của một nhóm cài đặt.</summary>
    public static JsonObject Defaults(string key) => key switch
    {
        "general" => new() { ["instance_name"] = "", ["admin_email"] = "", ["instance_id"] = "", ["only_admin_can_create_workspace"] = false },
        "email" => new() { ["host"] = "", ["port"] = "587", ["sender_email"] = "", ["security"] = "TLS", ["username"] = "", ["password_set"] = false },
        "auth" => new() { ["allow_public_signup"] = true, ["magic_code"] = true, ["password"] = true, ["google"] = false, ["github"] = false, ["gitlab"] = false },
        "oauth" => new()
        {
            ["google_client_id"] = "",
            ["google_client_secret_set"] = false,
            ["github_client_id"] = "",
            ["github_client_secret_set"] = false,
            ["gitlab_client_id"] = "",
            ["gitlab_client_secret_set"] = false,
            ["gitlab_host"] = "",
        },
        "ai" => new() { ["model"] = "gpt-4o-mini", ["api_key_set"] = false },
        "image" => new() { ["unsplash_access_key_set"] = false },
        "github_app" => new()
        {
            ["app_id"] = "",
            ["app_name"] = "",
            ["client_id"] = "",
            ["client_secret_set"] = false,
            ["private_key_set"] = false,
            ["webhook_secret_set"] = false,
        },
        _ => new(),
    };

    /// <summary>Port of InstanceSettingsHandler.UpdateSetting merge logic. Returns the decrypted saved section.</summary>
    public async Task<JsonObject> UpdateAsync(string key, JsonObject req, CancellationToken ct)
    {
        var existing = await store.GetAsync(key, ct);
        JsonObject Base() => existing is null ? new JsonObject() : (JsonObject)existing.DeepClone();
        JsonObject value = req;

        switch (key)
        {
            case "general":
                {
                    var merged = Base();
                    if (req.TryGetPropertyValue("instance_name", out var n))
                    {
                        merged["instance_name"] = n?.DeepClone();
                    }
                    if (req.TryGetPropertyValue("only_admin_can_create_workspace", out var o))
                    {
                        merged["only_admin_can_create_workspace"] = o?.DeepClone();
                    }
                    value = merged;
                    break;
                }
            case "email":
                value = MergeWithSecrets(Base(), req, new() { ["password"] = "password_set" }, copyOthers: true);
                break;
            case "ai":
                value = MergeWithSecrets(Base(), req, new() { ["api_key"] = "api_key_set" }, copyOthers: true);
                break;
            case "image":
                value = MergeWithSecrets(Base(), req, new() { ["unsplash_access_key"] = "unsplash_access_key_set" }, copyOthers: true);
                break;
            case "auth":
                {
                    var merged = existing is null ? Defaults("auth") : Base();
                    foreach (var (k, v) in req)
                    {
                        merged[k] = v?.DeepClone();
                    }
                    value = merged;
                    break;
                }
            case "oauth":
                value = MergeWithSecrets(Base(), req, new()
                {
                    ["google_client_secret"] = "google_client_secret_set",
                    ["github_client_secret"] = "github_client_secret_set",
                    ["gitlab_client_secret"] = "gitlab_client_secret_set",
                }, copyOthers: true);
                break;
            case "github_app":
                {
                    var merged = existing is null ? Defaults("github_app") : Base();
                    foreach (var f in new[] { "app_id", "app_name", "client_id" })
                    {
                        if (req.TryGetPropertyValue(f, out var v))
                        {
                            merged[f] = v?.DeepClone();
                        }
                    }
                    value = MergeWithSecrets(merged, req, new()
                    {
                        ["client_secret"] = "client_secret_set",
                        ["private_key"] = "private_key_set",
                        ["webhook_secret"] = "webhook_secret_set",
                    }, copyOthers: false);
                    break;
                }
        }

        await store.UpsertAsync(key, value, ct);
        if (SectionUpdated is { } h)
        {
            foreach (var d in h.GetInvocationList().Cast<Func<string, Task>>())
            {
                try
                {
                    await d(key);
                }
                catch { /* stale client preferable to a 500 (as Go) */ }
            }
        }
        return DecryptSecrets(key, value);
    }

    // Non-secret request keys overwrite; secret keys are encrypted only when a non-empty string is sent.
    /// <summary>Gộp cài đặt mới vào cài đặt cũ, mã hoá các bí mật được gửi lên.</summary>
    private static JsonObject MergeWithSecrets(JsonObject merged, JsonObject req, Dictionary<string, string> secrets, bool copyOthers)
    {
        foreach (var (k, v) in req)
        {
            if (secrets.ContainsKey(k))
            {
                continue;
            }
            if (copyOthers)
            {
                merged[k] = v?.DeepClone();
            }
        }
        foreach (var (field, setKey) in secrets)
        {
            if (req[field] is JsonValue v && v.TryGetValue<string>(out var s) && s != "")
            {
                merged[field] = InstanceCrypto.Encrypt(s);
                merged[setKey] = true;
            }
        }
        return merged;
    }
}
