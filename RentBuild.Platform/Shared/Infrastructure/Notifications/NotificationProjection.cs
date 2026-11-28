using RentBuild.Platform.Shared.Domain.Model.Aggregates;
using RentBuild.Platform.Shared.Domain.Model.Notifications;
using RentBuild.Platform.Shared.Infrastructure.Persistence.EntityFrameworkCore.Configuration;
using RentBuild.Platform.Iam.Domain.Model.Aggregates;
using RentBuild.Platform.Profiles.Domain.Model.Aggregates;
using RentBuild.Platform.Inventory.Domain.Model.Aggregates;
using RentBuild.Platform.Rentals.Domain.Model.Aggregates;
using RentBuild.Platform.Maintenance.Domain.Model.Aggregates;
using RentBuild.Platform.Subscriptions.Domain.Model.Aggregates;
namespace RentBuild.Platform.Shared.Infrastructure.Notifications;

/// <summary>Composes the inbox in infrastructure without coupling bounded context domains.</summary>
/// <remarks>RentBuild — DataFlux integration.</remarks>
public sealed class NotificationProjection(AppDbContext db, IConfiguration configuration)
{
    public void Append(AggregateRoot root, DomainEvent fact)
    {
        (string Source, int[] Recipients)? target = root switch
        {
            User u => ("iam", [u.Id]),
            CompanyProfile p => ("profiles", [p.UserId]),
            Equipment e => ("inventory", [e.UserId]),
            UserSubscription s => ("subscriptions", [s.UserId]),
            MaintenanceRecord m => ("maintenance", [m.OwnerUserId]),
            Incident i => ("maintenance", [i.OwnerUserId]),
            RentalRequest r => ("rentals", fact.Name is "RentalRequestSubmitted" or "RentalRequestRescheduled"
                ? [r.RentalCompanyUserId] : [r.ConstructionUserId]),
            Rental r when fact.Name is "RentalDelivered" or "RentalCompleted" => ("rentals", [r.ConstructionUserId]),
            _ => null
        };
        if (target is not { } t)
            return;
        foreach (var recipient in t.Recipients.Distinct())
            db.Add(new NotificationItem(t.Source, recipient, root.Id, fact.Name, fact.OccurredAt,
                configuration.GetValue("Notifications:EmailEnabled", false)));
    }
}
