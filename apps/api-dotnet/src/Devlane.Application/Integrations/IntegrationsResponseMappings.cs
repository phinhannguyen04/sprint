using Devlane.Application.Common;
using Devlane.Domain.Integrations;

namespace Devlane.Application.Integrations;

/// <summary>Chuyển entity của Integrations thành dữ liệu trả về.</summary>
public static class IntegrationsResponseMappings
{
    /// <summary>Dữ liệu trả về của lần export.</summary>
    public static ExporterResponse ToResponse(this ExporterRow e) => new()
    {
        Id = e.Id,
        Name = ResponseValues.Text(e.Name),
        Type = e.Type,
        Provider = e.Provider,
        Status = e.Status,
        Reason = ResponseValues.Text(e.Reason),
        Filters = ResponseValues.FilledObject(e.Filters),
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
        WorkspaceId = e.WorkspaceId,
        InitiatedById = e.InitiatedById,
    };

    /// <summary>Dữ liệu trả về của liên kết pull request/issue GitHub.</summary>
    public static GithubIssueSyncResponse ToResponse(this GithubIssueSyncRow e) => new()
    {
        Id = e.Id,
        RepoIssueId = e.RepoIssueId,
        GithubIssueId = e.GithubIssueId,
        IssueUrl = e.IssueUrl,
        IssueId = e.IssueId,
        RepositorySyncId = e.RepositorySyncId,
        ProjectId = e.ProjectId,
        WorkspaceId = e.WorkspaceId,
        Kind = e.Kind,
        State = e.State,
        Title = ResponseValues.Text(e.Title),
        Draft = e.Draft,
        MergedAt = ResponseValues.Utc(e.MergedAt),
        ClosedAt = ResponseValues.Utc(e.ClosedAt),
        AuthorLogin = ResponseValues.Text(e.AuthorLogin),
        BaseBranch = ResponseValues.Text(e.BaseBranch),
        HeadBranch = ResponseValues.Text(e.HeadBranch),
        DetectionSource = ResponseValues.Text(e.DetectionSource),
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
        CreatedById = e.CreatedById,
        UpdatedById = e.UpdatedById,
    };

    /// <summary>Dữ liệu trả về của repository GitHub.</summary>
    public static GithubRepositoryResponse ToResponse(this GithubRepositoryRow e) => new()
    {
        Id = e.Id,
        Name = e.Name,
        Url = ResponseValues.Text(e.Url),
        Config = ResponseValues.FilledObject(e.Config),
        RepositoryId = e.RepositoryId,
        Owner = e.Owner,
        ProjectId = e.ProjectId,
        WorkspaceId = e.WorkspaceId,
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
        CreatedById = e.CreatedById,
        UpdatedById = e.UpdatedById,
    };

    /// <summary>Dữ liệu trả về của cấu hình đồng bộ GitHub.</summary>
    public static GithubRepositorySyncResponse ToResponse(this GithubRepositorySyncRow e) => new()
    {
        Id = e.Id,
        RepositoryId = e.RepositoryId,
        ActorId = e.ActorId,
        WorkspaceIntegrationId = e.WorkspaceIntegrationId,
        LabelId = e.LabelId,
        ProjectId = e.ProjectId,
        WorkspaceId = e.WorkspaceId,
        AutoLink = e.AutoLink,
        AutoCloseOnMerge = e.AutoCloseOnMerge,
        InProgressStateId = e.InProgressStateId,
        DoneStateId = e.DoneStateId,
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
        CreatedById = e.CreatedById,
        UpdatedById = e.UpdatedById,
    };

    /// <summary>Dữ liệu trả về của lần import.</summary>
    public static ImporterResponse ToResponse(this ImporterRow e) => new()
    {
        Id = e.Id,
        Service = e.Service,
        Status = e.Status,
        Metadata = ResponseValues.FilledObject(e.Metadata),
        Config = ResponseValues.FilledObject(e.Config),
        TotalCount = e.TotalCount,
        ProcessedCount = e.ProcessedCount,
        ErrorCount = e.ErrorCount,
        ErrorMessage = ResponseValues.Text(e.ErrorMessage),
        SourceFilename = ResponseValues.Text(e.SourceFilename),
        ProjectId = e.ProjectId,
        WorkspaceId = e.WorkspaceId,
        InitiatedById = e.InitiatedById,
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
        CreatedById = e.CreatedById,
        UpdatedById = e.UpdatedById,
    };

    /// <summary>Dữ liệu trả về của tích hợp.</summary>
    public static IntegrationResponse ToResponse(this IntegrationRow e) => new()
    {
        Id = e.Id,
        Title = e.Title,
        Provider = e.Provider,
        Network = e.Network,
        Description = ResponseValues.FilledObject(e.Description),
        Author = ResponseValues.Text(e.Author),
        WebhookUrl = ResponseValues.Text(e.WebhookUrl),
        RedirectUrl = ResponseValues.Text(e.RedirectUrl),
        Metadata = ResponseValues.FilledObject(e.Metadata),
        Verified = e.Verified,
        AvatarUrl = ResponseValues.Text(e.AvatarUrl),
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
        CreatedById = e.CreatedById,
        UpdatedById = e.UpdatedById,
    };

    /// <summary>Dữ liệu trả về của liên kết kênh Slack.</summary>
    public static SlackChannelLinkResponse ToResponse(this SlackChannelLinkRow e) => new()
    {
        Id = e.Id,
        WorkspaceIntegrationId = e.WorkspaceIntegrationId,
        ProjectId = e.ProjectId,
        WorkspaceId = e.WorkspaceId,
        ChannelId = e.ChannelId ?? "",
        ChannelName = e.ChannelName ?? "",
        Events = ResponseValues.Object(e.Events) ?? [],
        ActorId = e.ActorId,
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
        CreatedById = e.CreatedById,
        UpdatedById = e.UpdatedById,
    };

    /// <summary>Dữ liệu trả về của tích hợp đã cài trong workspace.</summary>
    public static WorkspaceIntegrationResponse ToResponse(this WorkspaceIntegrationRow e) => new()
    {
        Id = e.Id,
        WorkspaceId = e.WorkspaceId,
        ActorId = e.ActorId,
        IntegrationId = e.IntegrationId,
        ApiTokenId = e.ApiTokenId,
        Metadata = ResponseValues.FilledObject(e.Metadata),
        Config = ResponseValues.FilledObject(e.Config, without: "bot_token"),
        InstallationId = e.InstallationId,
        AccountLogin = ResponseValues.Text(e.AccountLogin),
        AccountType = ResponseValues.Text(e.AccountType),
        AccountAvatarUrl = ResponseValues.Text(e.AccountAvatarUrl),
        SuspendedAt = ResponseValues.Utc(e.SuspendedAt),
        CreatedAt = ResponseValues.Utc(e.CreatedAt),
        UpdatedAt = ResponseValues.Utc(e.UpdatedAt),
        CreatedById = e.CreatedById,
        UpdatedById = e.UpdatedById,
        Provider = ResponseValues.Text(e.Provider),
    };
}
