using RentBuild.Platform.Iam.Domain.Model.Aggregates;
using RentBuild.Platform.Profiles.Domain.Model.Aggregates;
using RentBuild.Platform.Inventory.Domain.Model.Aggregates;
using RentBuild.Platform.Subscriptions.Domain.Model.Aggregates;
using RentBuild.Platform.Rentals.Domain.Model.Aggregates;
using RentBuild.Platform.Maintenance.Domain.Model.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using RentBuild.Platform.Shared.Domain.Model.Aggregates;
using RentBuild.Platform.Inventory.Domain.Model.Entities;
namespace RentBuild.Platform.Shared.Infrastructure.Persistence.EntityFrameworkCore.Configuration;

public sealed class DomainEventLog
{
    public long Id
    {
        get; set;
    }
    public string AggregateType { get; set; } = ""; public int AggregateId
    {
        get; set;
    }
    public string Name { get; set; } = ""; public DateTimeOffset OccurredAt
    {
        get; set;
    }
}
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<User>().ToTable("iam_users").HasIndex(x => x.Email).IsUnique();
        model.Entity<User>().Property(x => x.Email).HasMaxLength(254);
        model.Entity<PasswordResetToken>().ToTable("iam_password_reset_tokens").HasIndex(x => x.Hash).IsUnique();
        model.Entity<CompanyProfile>().ToTable("profiles_company_profiles").HasIndex(x => x.UserId).IsUnique();
        model.Entity<CompanyProfile>().OwnsOne(x => x.Address);
        model.Entity<Equipment>().ToTable("inventory_equipment").HasIndex(x => new { x.UserId, x.Code }).IsUnique();
        model.Entity<Equipment>().Property(x => x.Code).HasMaxLength(60);
        model.Entity<Equipment>().Property(x => x.Status).HasConversion<string>();
        model.Entity<Equipment>().OwnsOne(x => x.RentalRate, rate => { rate.Property(x => x.DailyRate).HasPrecision(18, 2); rate.Property(x => x.WeeklyRate).HasPrecision(18, 2); rate.Property(x => x.Currency).HasMaxLength(3); });
        model.Entity<Equipment>().HasMany(x => x.AvailabilityBlocks).WithOne().HasForeignKey(x => x.EquipmentId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<Equipment>().Navigation(x => x.AvailabilityBlocks).HasField("_blocks").UsePropertyAccessMode(PropertyAccessMode.Field);
        model.Entity<Equipment>().Ignore(x => x.CanDelete);
        model.Entity<AvailabilityBlock>().ToTable("inventory_availability_blocks");
        model.Entity<EquipmentCategory>().ToTable("inventory_equipment_categories");
        model.Entity<SubscriptionPlan>().ToTable("subscriptions_plans").Property(x => x.PriceAmount).HasPrecision(18, 2);
        model.Entity<UserSubscription>().ToTable("subscriptions_user_subscriptions");
        model.Entity<RentalRequest>().ToTable("rentals_requests");
        model.Entity<RentalRequest>().OwnsOne(x => x.Period, p => { p.Property(x => x.StartDate); p.Property(x => x.EndDate); });
        model.Entity<RentalRequest>().Property(x => x.Status).HasConversion<string>();
        model.Entity<Rental>().ToTable("rentals_rentals").HasIndex(x => x.RentalRequestId).IsUnique();
        model.Entity<Rental>().OwnsOne(x => x.Period, p => { p.Property(x => x.StartDate); p.Property(x => x.EndDate); });
        model.Entity<Rental>().Property(x => x.Status).HasConversion<string>();
        model.Entity<Delivery>().ToTable("rentals_deliveries").HasIndex(x => x.RentalId).IsUnique();
        model.Entity<EquipmentReturn>().ToTable("rentals_returns").HasIndex(x => x.RentalId).IsUnique();
        model.Entity<MaintenanceRecord>().ToTable("maintenance_records");
        model.Entity<Incident>().ToTable("maintenance_incidents");
        model.Entity<MaintenanceActivity>().ToTable("maintenance_activities");
        var verification = model.Entity<EmailVerification>();
        verification.ToTable("iam_email_verifications").HasKey(v => v.UserId);
        verification.Property(v => v.UserId).HasColumnName("user_id").ValueGeneratedNever();
        verification.Property(v => v.TokenHash).HasColumnName("token_hash").HasMaxLength(64);
        verification.HasIndex(v => v.TokenHash).IsUnique();
        verification.Property(v => v.ProtectedToken).HasColumnName("protected_token").HasMaxLength(3000);
        verification.Property(v => v.RequestedAt).HasColumnName("requested_at").IsConcurrencyToken();
        verification.Property(v => v.ExpiresAt).HasColumnName("expires_at");
        verification.Property(v => v.VerifiedAt).HasColumnName("verified_at");
        verification.Property(v => v.MailStatus).HasColumnName("mail_status").HasMaxLength(16);
        var checkout = model.Entity<SubscriptionCheckout>();
        checkout.ToTable("subscriptions_checkouts").HasKey(c => c.Reference);
        checkout.Property(c => c.Reference).HasColumnName("reference").HasMaxLength(36);
        checkout.Property(c => c.UserId).HasColumnName("user_id");
        checkout.Property(c => c.PlanId).HasColumnName("plan_id");
        checkout.Property(c => c.AmountMinor).HasColumnName("amount_minor");
        checkout.Property(c => c.ExpiresAt).HasColumnName("expires_at");
        checkout.Property(c => c.SessionId).HasColumnName("session_id").HasMaxLength(255);
        checkout.HasIndex(c => c.SessionId).IsUnique();
        checkout.Property(c => c.CheckoutUrl).HasColumnName("checkout_url").HasMaxLength(1000);
        checkout.Property(c => c.Status).HasColumnName("status").HasMaxLength(16);
        checkout.Property(c => c.SubscriptionId).HasColumnName("subscription_id");
        var notification = model.Entity<RentBuild.Platform.Shared.Domain.Model.Notifications.NotificationItem>();
        notification.ToTable("shared_notifications");
        notification.Property(n => n.Id).HasColumnName("id");
        notification.Property(n => n.Source).HasColumnName("source").HasMaxLength(32);
        notification.Property(n => n.RecipientId).HasColumnName("recipient_id");
        notification.Property(n => n.ReferenceId).HasColumnName("reference_id");
        notification.Property(n => n.Type).HasColumnName("type").HasMaxLength(100);
        notification.Property(n => n.OccurredAt).HasColumnName("occurred_at");
        notification.Property(n => n.ReadAt).HasColumnName("read_at");
        notification.Property(n => n.EmailStatus).HasColumnName("email_status").HasMaxLength(16);
        notification.HasIndex(n => new { n.RecipientId, n.Source, n.OccurredAt }).HasDatabaseName("ix_notifications_inbox");
        model.Entity<DomainEventLog>().ToTable("shared_domain_events");
        foreach (var entity in model.Model.GetEntityTypes().Where(t => typeof(AggregateRoot).IsAssignableFrom(t.ClrType)))
        {
            model.Entity(entity.ClrType).Ignore(nameof(AggregateRoot.DomainEvents));
        }
        // One UTC representation works with the SQLite, MySQL and PostgreSQL providers.
        foreach (var property in model.Model.GetEntityTypes().SelectMany(t => t.GetProperties()))
        {
            if (property.ClrType == typeof(DateTimeOffset))
                property.SetValueConverter(new ValueConverter<DateTimeOffset, long>(v => v.UtcTicks, v => new DateTimeOffset(v, TimeSpan.Zero)));
            if (property.ClrType == typeof(DateTimeOffset?))
                property.SetValueConverter(new ValueConverter<DateTimeOffset?, long?>(v => v.HasValue ? v.Value.UtcTicks : null, v => v.HasValue ? new DateTimeOffset(v.Value, TimeSpan.Zero) : null));
        }
    }
}
