using System.Text.Json.Nodes;
using Devlane.Application.Common.Security;
using Devlane.Application.Email;
using Devlane.Application.Instance;

namespace Devlane.Application.Integrations;

/// <summary>Reads the instance "email" section (password decrypted with INSTANCE_ENCRYPTION_KEY). Port of mail.getEmailSettings.</summary>
public sealed class InstanceSmtpSettingsProvider(IInstanceSettings settings) : ISmtpSettingsProvider
{
    /// <inheritdoc />
    public async Task<SmtpSettings?> GetAsync(CancellationToken ct = default)
    {
        var v = await settings.GetAsync("email", ct);
        if (v is null)
        {
            return null;
        }
        string S(string k) => v[k] is JsonValue j && j.TryGetValue<string>(out var s) ? s.Trim() : "";
        var host = S("host");
        if (host == "")
        {
            return null;
        }
        var port = 587;
        if (v["port"] is JsonValue pv)
        {
            if (pv.TryGetValue<string>(out var ps) && int.TryParse(ps, out var pn))
            {
                port = pn;
            }
            else if (pv.TryGetValue<double>(out var pd))
            {
                port = (int)pd;
            }
        }
        var raw = v["password"] is JsonValue pw && pw.TryGetValue<string>(out var pwd) ? pwd : "";
        var password = "";
        if (raw != "")
        {
            try
            {
                password = InstanceCrypto.Decrypt(raw);
            }
            catch
            {
                password = "";
            }
            if (raw.StartsWith("enc:", StringComparison.Ordinal) && password == "")
            {
                throw new InvalidOperationException("SMTP password cannot be decrypted: ensure INSTANCE_ENCRYPTION_KEY matches the key used when the password was saved, or open instance email settings and save the SMTP password again");
            }
        }
        return new SmtpSettings { Host = host, Port = port, SenderEmail = S("sender_email"), Security = S("security"), Username = S("username"), Password = password };
    }
}
