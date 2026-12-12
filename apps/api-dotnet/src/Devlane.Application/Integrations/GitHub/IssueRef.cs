namespace Devlane.Application.Integrations.GitHub;

public sealed record IssueRef(string Identifier, int Number, bool Closes)
{
    /// <inheritdoc />
    public override string ToString() => Identifier + "-" + Number;
}
