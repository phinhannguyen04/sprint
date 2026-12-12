namespace Devlane.Application.Email;

public static class MailLog
{
    public static void SendAttempt(ILogger log, string to, string subject, string kind, string? inviteUrl) =>
        log.LogInformation("mail send attempt to={To} subject={Subject} kind={Kind} invite_url={InviteUrl}", to, subject, kind, inviteUrl);
    public static void Sent(ILogger log, string to, string subject, string? inviteUrl) =>
        log.LogInformation("mail sent to={To} subject={Subject} invite_url={InviteUrl}", to, subject, inviteUrl);
    public static void Failed(ILogger log, string to, string subject, string? inviteUrl, Exception ex) =>
        log.LogError("mail send failed to={To} subject={Subject} invite_url={InviteUrl} error={Error}", to, subject, inviteUrl, ex.Message);
    public static void Skip(ILogger log, string reason, string to, Exception ex) =>
        log.LogWarning("mail skip reason={Reason} to={To} error={Error}", reason, to, ex.Message);
}
