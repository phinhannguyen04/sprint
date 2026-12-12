using System.Text.Json.Serialization;
using Devlane.Api.Binding;

namespace Devlane.Api.Contracts.Instance;

/// <summary>Body cập nhật tuỳ chọn thông báo của người dùng.</summary>
public sealed class UpdateUserPreferencesRequest
{
    [JsonConverter(typeof(LenientConverter<bool?>))]
    public bool? PropertyChange { get; init; }
    [JsonConverter(typeof(LenientConverter<bool?>))]
    public bool? StateChange { get; init; }
    [JsonConverter(typeof(LenientConverter<bool?>))]
    public bool? Comment { get; init; }
    [JsonConverter(typeof(LenientConverter<bool?>))]
    public bool? Mention { get; init; }
    [JsonConverter(typeof(LenientConverter<bool?>))]
    public bool? IssueCompleted { get; init; }
    [JsonConverter(typeof(LenientConverter<bool?>))]
    public bool? EmailPropertyChange { get; init; }
    [JsonConverter(typeof(LenientConverter<bool?>))]
    public bool? EmailStateChange { get; init; }
    [JsonConverter(typeof(LenientConverter<bool?>))]
    public bool? EmailComment { get; init; }
    [JsonConverter(typeof(LenientConverter<bool?>))]
    public bool? EmailMention { get; init; }
    [JsonConverter(typeof(LenientConverter<bool?>))]
    public bool? EmailIssueCompleted { get; init; }
}
