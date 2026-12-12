namespace Devlane.Application.ViewsPages;

public sealed class VpException(VpError code) : Exception(code.ToString()) { public VpError Code { get; } = code; }
