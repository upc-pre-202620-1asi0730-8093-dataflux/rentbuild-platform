using Cortex.Mediator.Notifications;
using RentBuild.Platform.Shared.Application.Events;
using RentBuild.Platform.Shared.Infrastructure.Persistence.EntityFrameworkCore.Configuration;
namespace RentBuild.Platform.Shared.Infrastructure.Events;

/// <summary>Records the event in the transaction of the command that raised it.</summary>
public sealed class DomainEventLogHandler(AppDbContext db) : INotificationHandler<DomainEventRaised>
{
    public Task Handle(DomainEventRaised notification, CancellationToken cancellationToken)
    {
        var (root, e) = notification;
        db.Add(new DomainEventLog { AggregateType = root.GetType().Name, AggregateId = root.Id, Name = e.Name, OccurredAt = e.OccurredAt });
        return Task.CompletedTask;
    }
}
