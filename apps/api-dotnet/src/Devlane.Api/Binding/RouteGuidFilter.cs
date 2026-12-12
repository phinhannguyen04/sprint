using Devlane.Api.Common;
using Devlane.Api.Errors;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Devlane.Api.Binding;

/// <summary>Trả 400 cho id đầu tiên (theo thứ tự tham số) không đúng định dạng GUID.</summary>
public sealed class RouteGuidFilter : IActionFilter
{
    /// <inheritdoc />
    public void OnActionExecuting(ActionExecutingContext context)
    {
        foreach (var parameter in context.ActionDescriptor.Parameters)
        {
            if (parameter.BindingInfo?.BinderType != typeof(RouteGuidBinder) || context.ModelState[parameter.Name]?.Errors.Count is null or 0)
            {
                continue;
            }
            var info = ((Microsoft.AspNetCore.Mvc.Controllers.ControllerParameterDescriptor)parameter).ParameterInfo;
            var attribute = (RouteGuidAttribute)info.GetCustomAttributes(typeof(RouteGuidAttribute), false).Single();
            context.Result = new HttpResultAdapter(ApiResults.Err(400, attribute.Error));
            return;
        }
    }

    /// <inheritdoc />
    public void OnActionExecuted(ActionExecutedContext context)
    {
    }
}
