using Devlane.Application.Analytics;
using Devlane.Application.Auth;
using Devlane.Application.Caching;
using Devlane.Application.Common;
using Devlane.Application.Common.Interfaces;
using Devlane.Application.CyclesModules;
using Devlane.Application.Email;
using Devlane.Application.EpicsEstimates;
using Devlane.Application.Instance;
using Devlane.Application.Integrations;
using Devlane.Application.Integrations.GitHub;
using Devlane.Application.Issues;
using Devlane.Application.Messaging;
using Devlane.Application.Notifications;
using Devlane.Application.Projects;
using Devlane.Application.Realtime;
using Devlane.Application.Users;
using Devlane.Application.ViewsPages;
using Devlane.Application.Webhooks;
using Devlane.Application.WorkspaceExtras;
using Devlane.Application.Workspaces;
using Devlane.Infrastructure.Caching;
using Devlane.Infrastructure.Email;
using Devlane.Infrastructure.Hosting;
using Devlane.Infrastructure.Integrations;
using Devlane.Infrastructure.Messaging;
using Devlane.Infrastructure.Persistence;
using Devlane.Infrastructure.Persistence.Analytics;
using Devlane.Infrastructure.Persistence.Auth;
using Devlane.Infrastructure.Persistence.CyclesModules;
using Devlane.Infrastructure.Persistence.EpicsEstimates;
using Devlane.Infrastructure.Persistence.Instance;
using Devlane.Infrastructure.Persistence.Integrations;
using Devlane.Infrastructure.Persistence.Issues;
using Devlane.Infrastructure.Persistence.Notifications;
using Devlane.Infrastructure.Persistence.Projects;
using Devlane.Infrastructure.Persistence.Users;
using Devlane.Infrastructure.Persistence.ViewsPages;
using Devlane.Infrastructure.Persistence.WorkspaceExtras;
using Devlane.Infrastructure.Persistence.Workspaces;
using Devlane.Infrastructure.Realtime;
using Devlane.Infrastructure.Security;
using Devlane.Infrastructure.Spreadsheets;
using Devlane.Infrastructure.Storage;
using Devlane.Infrastructure.Webhooks;

namespace Devlane.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Đăng ký toàn bộ thành phần của tầng Infrastructure vào DI.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, AppConfig cfg)
    {
        AddPersistence(services, cfg);
        AddOptionalInfrastructure(services, cfg);
        AddExternalClients(services);
        return services;
    }

    /// <summary>Applies the embedded SQL migrations that have not run yet.</summary>
    public static Task MigrateDatabaseAsync(AppConfig cfg, ILogger log) => Migrator.RunAsync(cfg.OracleConnectionString, log);

    /// <summary>Đăng ký kết nối Oracle và các store.</summary>
    private static void AddPersistence(IServiceCollection services, AppConfig cfg)
    {
        DapperSetup.Configure();
        services.AddSingleton<IDbConnectionFactory>(new OracleConnectionFactory(cfg.OracleConnectionString));
        services.AddSingleton<IDatabaseHealth, OracleDatabaseHealth>();

        services.AddSingleton<IAccountStore, AccountStore>();
        services.AddSingleton<IAnalyticsStore, AnalyticsStore>();
        services.AddSingleton<IApiTokenStore, ApiTokenStore>();
        services.AddSingleton<IAttachmentStore, AttachmentStore>();
        services.AddSingleton<ICommentReactionStore, CommentReactionStore>();
        services.AddSingleton<ICommentStore, CommentStore>();
        services.AddSingleton<ICycleStore, CycleStore>();
        services.AddSingleton<IDirectMessageStore, DirectMessageStore>();
        services.AddSingleton<IEpicStore, EpicStore>();
        services.AddSingleton<IEstimateStore, EstimateStore>();
        services.AddSingleton<IFavoriteStore, FavoriteStore>();
        services.AddSingleton<IGithubStore, GithubStore>();
        services.AddSingleton<IImportExportStore, ImportExportStore>();
        services.AddSingleton<IInstanceAdminStore, InstanceAdminStore>();
        services.AddSingleton<IInstanceSettingStore, InstanceSettingStore>();
        services.AddSingleton<IIntakeStore, IntakeStore>();
        services.AddSingleton<IIntegrationStore, IntegrationStore>();
        services.AddSingleton<IIssueActivityStore, IssueActivityStore>();
        services.AddSingleton<IIssueStore, IssueStore>();
        services.AddSingleton<IIssueSubscriberStore, IssueSubscriberStore>();
        services.AddSingleton<IIssueTouchStore, IssueTouchStore>();
        services.AddSingleton<ILabelStore, LabelStore>();
        services.AddSingleton<IMemberInviteStore, MemberInviteStore>();
        services.AddSingleton<IModuleStore, ModuleStore>();
        services.AddSingleton<INotifPrefStore, NotifPrefStore>();
        services.AddSingleton<INotificationStore, NotificationStore>();
        services.AddSingleton<IPokerStore, PokerStore>();
        services.AddSingleton<IProjectStore, ProjectStore>();
        services.AddSingleton<ISearchStore, SearchStore>();
        services.AddSingleton<ISessionStore, SessionStore>();
        services.AddSingleton<ISlackLinkStore, SlackLinkStore>();
        services.AddSingleton<IStateStore, StateStore>();
        services.AddSingleton<IUserRecentVisitStore, UserRecentVisitStore>();
        services.AddSingleton<IUserStore, UserStore>();
        services.AddSingleton<IViewsPagesStore, ViewsPagesStore>();
        services.AddSingleton<IWebhookStore, WebhookStore>();
        services.AddSingleton<IWorkspaceStore, WorkspaceStore>();
    }

    // Redis, RabbitMQ and MinIO are optional: each has a disabled implementation, so an outage only logs a warning.
    /// <summary>Đăng ký các hạ tầng tuỳ chọn: Redis, RabbitMQ, lưu trữ file và consumer.</summary>
    private static void AddOptionalInfrastructure(IServiceCollection services, AppConfig cfg)
    {
        services.AddSingleton<IRedisService>(sp =>
        {
            var log = sp.GetRequiredService<ILoggerFactory>().CreateLogger("Redis");
            int.TryParse(Environment.GetEnvironmentVariable("REDIS_DB"), out var db);
            return (IRedisService?)RedisService.TryConnect(cfg.RedisAddr, Environment.GetEnvironmentVariable("REDIS_PASSWORD"), db, log)
                   ?? new NullRedisService();
        });

        services.AddSingleton(sp => RabbitMqHub.Connect(cfg.RabbitMqUrl, sp.GetRequiredService<ILoggerFactory>().CreateLogger("RabbitMQ")));
        services.AddSingleton<IQueuePublisher>(sp =>
            (IQueuePublisher?)RabbitMqPublisher.Create(sp.GetRequiredService<RabbitMqHub>(), sp.GetRequiredService<ILoggerFactory>().CreateLogger("RabbitMQ"))
            ?? new NullQueuePublisher());
        services.AddSingleton<IQueueHandler, EmailQueueHandler>();
        services.AddSingleton<IQueueHandler, WebhookQueueHandler>();
        services.AddSingleton<IQueueHandler, ImportQueueHandler>();
        services.AddSingleton<IQueueHandler, SlackPostQueueHandler>();
        services.AddHostedService<QueueConsumerService>();

        services.AddSingleton<IObjectStorage>(sp =>
            (IObjectStorage?)S3ObjectStorage.TryConnect(cfg, sp.GetRequiredService<ILoggerFactory>().CreateLogger("MinIO"))
            ?? new NullObjectStorage());

        // Connect to Redis/MinIO eagerly at startup (warn-only) instead of on the first request.
        services.AddHostedService<InfraWarmup>();
    }

    /// <summary>Đăng ký các adapter bên ngoài: băm mật khẩu, bảng tính, email, HTTP client.</summary>
    private static void AddExternalClients(IServiceCollection services)
    {
        services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();
        services.AddSingleton<ISpreadsheetWriter, ClosedXmlSpreadsheetWriter>();
        services.AddSingleton<IMailSender, SmtpMailSender>();
        services.AddSingleton<ISmtpTester, SmtpTester>();
        services.AddSingleton<IWebhookDispatcher, HttpWebhookDispatcher>();
        services.AddSingleton<IWebhookLogSink, DbWebhookLogSink>();
        services.AddSingleton<IGitHubClientFactory, GitHubClientFactory>();
        services.AddSingleton<ISlackClient, SlackClient>();
        services.AddSingleton<IUnsplashClient, UnsplashClient>();
        services.AddSingleton<RealtimeHub>();
        services.AddSingleton<IRealtimeHub>(sp => sp.GetRequiredService<RealtimeHub>());
    }
}
