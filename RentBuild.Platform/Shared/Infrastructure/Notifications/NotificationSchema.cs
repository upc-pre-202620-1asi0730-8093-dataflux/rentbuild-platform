using Microsoft.EntityFrameworkCore;
using RentBuild.Platform.Shared.Infrastructure.Persistence.EntityFrameworkCore.Configuration;
namespace RentBuild.Platform.Shared.Infrastructure.Notifications;

/// <summary>Adds the inbox table to existing databases without recreating business tables.</summary>
/// <remarks>RentBuild — DataFlux integration.</remarks>
public static class NotificationSchema
{
    public static Task EnsureAsync(AppDbContext db) => db.Database.ExecuteSqlRawAsync(db.Database.IsSqlite() ? """
        CREATE TABLE IF NOT EXISTS shared_notifications (
          id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
          source TEXT NOT NULL, recipient_id INTEGER NOT NULL, reference_id INTEGER NOT NULL,
          type TEXT NOT NULL, occurred_at INTEGER NOT NULL, read_at INTEGER NULL, email_status TEXT NOT NULL
        );
        CREATE INDEX IF NOT EXISTS ix_notifications_inbox ON shared_notifications(recipient_id, source, occurred_at);
        """ : """
        CREATE TABLE IF NOT EXISTS shared_notifications (
          id BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
          source VARCHAR(32) NOT NULL, recipient_id INT NOT NULL, reference_id INT NOT NULL,
          type VARCHAR(100) NOT NULL, occurred_at BIGINT NOT NULL, read_at BIGINT NULL, email_status VARCHAR(16) NOT NULL,
          INDEX ix_notifications_inbox (recipient_id, source, occurred_at)
        );
        """);
}
