namespace Devlane.Application.Common;

/// <summary>Lỗi nghiệp vụ của một service, phân loại bằng mã enum; tầng API đổi mã thành phản hồi HTTP.</summary>
public class ServiceException<TCode>(TCode code, string? message = null) : Exception(message ?? code.ToString())
    where TCode : struct, Enum
{
    /// <summary>Mã lỗi.</summary>
    public TCode Code { get; } = code;
}
