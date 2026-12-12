using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Devlane.Api.Binding;

/// <summary>Model binder của <see cref="RouteGuidAttribute"/>.</summary>
public sealed class RouteGuidBinder : IModelBinder
{
    /// <inheritdoc />
    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        var raw = bindingContext.ValueProvider.GetValue(bindingContext.FieldName).FirstValue;
        if (Guid.TryParse(raw, out var id))
        {
            bindingContext.Result = ModelBindingResult.Success(id);
        }
        else
        {
            bindingContext.ModelState.TryAddModelError(bindingContext.FieldName, "invalid id");
        }
        return Task.CompletedTask;
    }
}
