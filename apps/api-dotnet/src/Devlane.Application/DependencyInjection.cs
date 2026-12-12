using Devlane.Application.Analytics;
using Devlane.Application.Auth;
using Devlane.Application.Common.Interfaces;
using Devlane.Application.CyclesModules;
using Devlane.Application.Email;
using Devlane.Application.EpicsEstimates;
using Devlane.Application.Instance;
using Devlane.Application.Integrations;
using Devlane.Application.Issues;
using Devlane.Application.Notifications;
using Devlane.Application.Projects;
using Devlane.Application.ViewsPages;
using Devlane.Application.Webhooks;
using Devlane.Application.WorkspaceExtras;
using Devlane.Application.Workspaces;

namespace Devlane.Application;

public static class DependencyInjection
{
    /// <summary>Đăng ký các service của tầng Application vào DI.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Auth and workspaces
        services.AddSingleton<AuthService>();
        services.AddSingleton<WorkspaceService>();

        // Projects
        services.AddSingleton<ProjectService>();
        services.AddSingleton<StateService>();
        services.AddSingleton<LabelService>();
        services.AddSingleton<FavoriteService>();

        // Issues
        services.AddSingleton<IssueService>();
        services.AddSingleton<CommentService>();
        services.AddSingleton<AttachmentService>();
        services.AddSingleton<SearchService>();
        services.AddSingleton<RecentVisitService>();

        // Cycles and modules
        services.AddSingleton<CycleService>();
        services.AddSingleton<ModuleService>();

        // Epics, estimates, intake, poker
        services.AddSingleton<IssueSideEffects>();
        services.AddSingleton<EpicService>();
        services.AddSingleton<EstimateService>();
        services.AddSingleton<IntakeService>();
        services.AddSingleton<PokerService>();

        // Views and pages
        services.AddSingleton<ViewsPagesService>();

        // Instance administration
        services.AddSingleton<InstanceSettingsService>();
        services.AddSingleton<InstanceAccountService>();

        // Notifications and analytics
        services.AddSingleton<NotificationService>();
        services.AddSingleton<ChatService>();
        services.AddSingleton<AnalyticsService>();

        // Workspace extras
        services.AddSingleton<ApiTokenService>();
        services.AddSingleton<MemberInviteService>();
        services.AddSingleton<WebhookService>();

        // Integrations
        services.AddSingleton<IntegrationService>();
        services.AddSingleton<GithubEventService>();
        services.AddSingleton<ImportIssueWriter>();
        services.AddSingleton<ImporterService>();
        services.AddSingleton<ExportService>();

        services.AddSingleton<IInstanceSettings>(sp => sp.GetRequiredService<InstanceSettingsService>());
        services.AddSingleton<IAttachmentDownloadAuthorizer>(sp => sp.GetRequiredService<AttachmentService>());

        // Every IIssueEvents subscriber runs, in registration order.
        services.AddSingleton<IIssueEvents, IssueWebhookBridge>();
        services.AddSingleton<IIssueEvents, IssueNotifications>();

        services.AddSingleton<ISmtpSettingsProvider, InstanceSmtpSettingsProvider>();
        services.AddSingleton<IInviteMailer, QueueInviteMailer>();
        services.AddSingleton<IUserMailer, QueueUserMailer>();
        services.AddSingleton<IWebhookPublisher, WebhookPublisher>();

        return services;
    }
}
