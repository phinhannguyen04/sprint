namespace Devlane.Application.CyclesModules;

public sealed class CmException(CmError code) : Exception(code.ToString()) { public CmError Code { get; } = code; }
