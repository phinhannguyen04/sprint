namespace Devlane.Application.Email;

public sealed class SmtpSettings
{
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public string SenderEmail { get; set; } = "";
    /// <summary>"TLS" (STARTTLS required, default), "SSL" (implicit TLS) or "NONE".</summary>
    public string Security { get; set; } = "TLS";
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
}
