namespace Devlane.Application.Integrations;

public sealed class ExportException(ExpError code) : Exception(code.ToString())
{
    public ExpError Code { get; } = code;
}
