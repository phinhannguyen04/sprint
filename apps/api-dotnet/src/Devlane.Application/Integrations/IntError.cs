namespace Devlane.Application.Integrations;

public enum IntError
{
    NotFound, AlreadyInstalled, AppNotConfigured, InstallationFetch, InstallationAlreadyLinked, RepoSyncNotFound, RepoSyncExists, InvalidPrUrl,
    PrRepoMismatch, IssueLinkNotFound, Workspace, Project, BadRequest, Upstream,
}
