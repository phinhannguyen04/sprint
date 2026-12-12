namespace Devlane.Application.EpicsEstimates;

/// <summary>Lỗi mang sẵn mã HTTP và thông báo trả về.</summary>
public sealed class EeException(int status, string msg) : Exception(msg) { public int Status { get; } = status; }
