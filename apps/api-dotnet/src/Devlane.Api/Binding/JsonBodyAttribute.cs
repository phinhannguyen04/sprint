using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Devlane.Api.Binding;

/// <summary>
/// Đọc body JSON vào DTO. Body không đọc được (sai cú pháp, sai kiểu, sai content type) cho giá trị null,
/// để action tự trả lỗi theo đúng hợp đồng của endpoint.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class JsonBodyAttribute : ModelBinderAttribute
{
    public JsonBodyAttribute() : base(typeof(JsonBodyBinder)) => BindingSource = BindingSource.Custom;

    /// <summary>Body rỗng được coi là một DTO rỗng.</summary>
    public bool AllowEmpty { get; set; }

    /// <summary>So khớp tên trường không phân biệt hoa thường.</summary>
    public bool IgnoreCase { get; set; }

    /// <summary>Chấp nhận số được gửi dưới dạng chuỗi.</summary>
    public bool NumbersFromStrings { get; set; }
}
