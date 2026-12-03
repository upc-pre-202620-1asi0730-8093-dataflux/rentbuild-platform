using Cortex.Mediator.Notifications;
using RentBuild.Platform.Shared.Application.Events;
using RentBuild.Platform.Shared.Infrastructure.Notifications;
namespace RentBuild.Platform.Shared.Infrastructure.Events;

/// <summary>Adds the event to the inbox of its recipients in the transaction of the command that raised it.</summary>
public sealed class InboxNotificationHandler(NotificationProjection notifications) : INotificationHandler<DomainEventRaised>
{
    public Task Handle(DomainEventRaised notification, CancellationToken cancellationToken)
    {
        notifications.Append(notification.Aggregate, notification.Event);
        return Task.CompletedTask;
    }
}
