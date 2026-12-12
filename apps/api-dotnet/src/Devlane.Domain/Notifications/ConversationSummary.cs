namespace Devlane.Domain.Notifications;

public sealed record ConversationSummary(Guid PeerId, DirectMessage LastMessage, long Unread);
