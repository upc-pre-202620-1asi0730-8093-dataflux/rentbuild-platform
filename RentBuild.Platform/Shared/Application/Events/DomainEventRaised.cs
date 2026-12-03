using Cortex.Mediator.Notifications;
using RentBuild.Platform.Shared.Domain.Model.Aggregates;
namespace RentBuild.Platform.Shared.Application.Events;

/// <summary>Carries a domain event through Cortex.Mediator so the domain model stays free of the library.</summary>
public sealed record DomainEventRaised(AggregateRoot Aggregate, DomainEvent Event) : INotification;
