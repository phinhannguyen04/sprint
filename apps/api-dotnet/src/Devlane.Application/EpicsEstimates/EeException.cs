namespace Devlane.Application.EpicsEstimates;

/// <summary>Carries the HTTP status + message the Go handler would have answered with.</summary>
public sealed class EeException(int status, string msg) : Exception(msg) { public int Status { get; } = status; }
