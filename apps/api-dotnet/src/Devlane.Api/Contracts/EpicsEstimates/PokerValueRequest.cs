using System.Text.Json.Serialization;
using Devlane.Api.Binding;

namespace Devlane.Api.Contracts.EpicsEstimates;

/// <summary>Body bỏ phiếu hoặc chốt ước lượng.</summary>
public sealed class PokerValueRequest
{
    [JsonConverter(typeof(LenientConverter<string>))]
    public string? Value { get; init; }
}
