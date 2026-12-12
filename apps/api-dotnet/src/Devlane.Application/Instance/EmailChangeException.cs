namespace Devlane.Application.Instance;

public sealed class EmailChangeException(string message, bool conflict) : Exception(message)
{
    public bool Conflict { get; } = conflict;
}
