using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace Devlane.Api.Binding;

/// <summary>Model binder của <see cref="JsonBodyAttribute"/>.</summary>
public sealed class JsonBodyBinder : IModelBinder
{
    private static readonly JsonSerializerOptions[] Options =
    [
        Create(ignoreCase: false, numbersFromStrings: false), Create(ignoreCase: false, numbersFromStrings: true),
        Create(ignoreCase: true, numbersFromStrings: false), Create(ignoreCase: true, numbersFromStrings: true),
    ];

    /// <inheritdoc />
    public async Task BindModelAsync(ModelBindingContext bindingContext)
    {
        var parameter = (ControllerParameterDescriptor)bindingContext.ActionContext.ActionDescriptor.Parameters
            .Single(p => p.Name == bindingContext.FieldName);
        var settings = (JsonBodyAttribute)parameter.ParameterInfo.GetCustomAttributes(typeof(JsonBodyAttribute), false).Single();
        var options = Options[(settings.IgnoreCase ? 2 : 0) + (settings.NumbersFromStrings ? 1 : 0)];
        var context = bindingContext.HttpContext;

        if (settings.AllowEmpty && await IsEmptyAsync(context.Request, context.RequestAborted))
        {
            bindingContext.Result = ModelBindingResult.Success(Activator.CreateInstance(bindingContext.ModelType));
            return;
        }
        object? model = null;
        try
        {
            model = await context.Request.ReadFromJsonAsync(bindingContext.ModelType, options, context.RequestAborted);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or BadHttpRequestException)
        {
            // The action answers with its own error for an unreadable body.
        }
        if (model is not null)
        {
            // Request contracts are validated by the actions themselves.
            bindingContext.ValidationState.Add(model, new ValidationStateEntry { SuppressValidation = true });
        }
        bindingContext.Result = ModelBindingResult.Success(model);
    }

    /// <summary>Kiểm tra body có rỗng hay không mà không làm mất nội dung.</summary>
    private static async Task<bool> IsEmptyAsync(HttpRequest request, CancellationToken ct)
    {
        request.EnableBuffering();
        using var reader = new StreamReader(request.Body, leaveOpen: true);
        var text = await reader.ReadToEndAsync(ct);
        request.Body.Position = 0;
        return string.IsNullOrWhiteSpace(text);
    }

    /// <summary>Tạo cấu hình JSON cho một kiểu đọc.</summary>
    private static JsonSerializerOptions Create(bool ignoreCase, bool numbersFromStrings) => new()
    {
        Converters = { new FlexibleGuidConverter() },
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = ignoreCase,
        NumberHandling = numbersFromStrings ? JsonNumberHandling.AllowReadingFromString : JsonNumberHandling.Strict,
    };
}
