namespace Devlane.Api.Contracts.Notifications;

/// <summary>Body tạm ẩn thông báo.</summary>
public sealed record SnoozeNotificationRequest(DateTimeOffset? Until);
