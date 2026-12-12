using System.Text.Json.Serialization;
using Devlane.Api.Binding;

namespace Devlane.Api.Contracts.Projects;

/// <summary>Body đổi vai trò thành viên project.</summary>
public sealed class UpdateProjectMemberRequest
{
    [JsonConverter(typeof(LenientConverter<short?>))]
    public short? Role { get; init; }
}
