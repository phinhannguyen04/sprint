namespace Devlane.Domain.Users;

public sealed class EmailChangeRequest
{
    public string NewEmail { get; set; } = "";
    public string CodeHash { get; set; } = "";
    public int Attempts { get; set; }
    public DateTime ExpiresAt { get; set; }
}
