namespace Devlane.Application.Integrations;

public sealed class IntegrationException(IntError code, string message) : Exception(message)
{
    public IntError Code { get; } = code;
}
