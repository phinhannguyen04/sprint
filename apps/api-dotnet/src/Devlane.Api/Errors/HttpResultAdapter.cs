using Microsoft.AspNetCore.Mvc;

namespace Devlane.Api.Errors;

/// <summary>Cho phép một <see cref="IResult"/> làm kết quả của MVC filter.</summary>
internal sealed class HttpResultAdapter(IResult result) : IActionResult
{
    /// <inheritdoc />
    public Task ExecuteResultAsync(ActionContext context) => result.ExecuteAsync(context.HttpContext);
}
