namespace Devlane.Application.Integrations;

public sealed class ImportException(ImpError code, string message) : Exception(message)
{
    public ImpError Code { get; } = code;
}
