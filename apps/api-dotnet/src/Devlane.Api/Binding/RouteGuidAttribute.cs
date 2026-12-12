using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Devlane.Api.Binding;

/// <summary>Id dạng GUID trên route. Sai định dạng thì <see cref="RouteGuidFilter"/> trả 400 với <see cref="Error"/>.</summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class RouteGuidAttribute : ModelBinderAttribute
{
    public RouteGuidAttribute(string error) : base(typeof(RouteGuidBinder))
    {
        Error = error;
        BindingSource = BindingSource.Path;
    }

    public string Error { get; }
}
