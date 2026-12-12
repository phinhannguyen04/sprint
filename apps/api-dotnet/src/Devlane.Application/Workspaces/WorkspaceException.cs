namespace Devlane.Application.Workspaces;

public sealed class WorkspaceException(WsError code) : Exception(code.ToString()) { public WsError Code { get; } = code; }
