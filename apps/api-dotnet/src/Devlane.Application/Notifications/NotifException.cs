namespace Devlane.Application.Notifications;

public sealed class NotifException(NotifError code) : Exception(code.ToString()) { public NotifError Code { get; } = code; }
