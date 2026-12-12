using System.Text.Json.Serialization;
using Devlane.Api.Binding;

namespace Devlane.Api.Contracts.Issues;

/// <summary>Body chuyển đổi issue và epic.</summary>
public sealed class ConvertIssueRequest
{
    [JsonConverter(typeof(LenientConverter<bool?>))]
    public bool? IsEpic { get; init; }
}
