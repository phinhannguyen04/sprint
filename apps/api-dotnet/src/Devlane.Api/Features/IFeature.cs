namespace Devlane.Api.Features;

/// <summary>
/// One vertical slice of the API (store + service + endpoints). Implementations are discovered by reflection in
/// Program.cs, so adding a feature never requires editing a shared file. Put each feature under Features/&lt;Name&gt;/.
/// </summary>
public interface IFeature
{
    /// <summary>Register stores/services/hosted services.</summary>
    void Register(IServiceCollection services, Devlane.Api.Config.AppConfig cfg);

    /// <summary>
    /// Map routes. <paramref name="api"/> is the "/api" group and already requires authentication.
    /// <paramref name="root"/> is the app root for the few unauthenticated routes (call .AllowAnonymous()) or /auth/*.
    /// </summary>
    void Map(RouteGroupBuilder api, IEndpointRouteBuilder root);
}
