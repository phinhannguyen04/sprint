namespace Devlane.Application.WorkspaceExtras;

public sealed class ExtrasException(ExError code) : Exception(code.ToString()) { public ExError Code { get; } = code; }
