namespace Devlane.Api.Errors;

/// <summary>Khai báo phản hồi của một action cho một mã lỗi nghiệp vụ.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class ErrorResponseAttribute(object code, int status, string message) : Attribute
{
    public object Code { get; } = code;
    public int Status { get; } = status;
    public string Message { get; } = message;
}
