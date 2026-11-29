using Microsoft.EntityFrameworkCore;
using RentBuild.Platform.Shared.Infrastructure.Persistence.EntityFrameworkCore.Configuration;
namespace RentBuild.Platform.Shared.Infrastructure.Integrations;
/// <summary>Additive schemas for optional external integrations; existing business data is retained.</summary>
/// <remarks>RentBuild — DataFlux integration.</remarks>
public static class IntegrationSchema
{
    public static async Task EnsureAsync(AppDbContext db)
    {
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS iam_email_verifications (
              user_id INTEGER NOT NULL PRIMARY KEY, token_hash VARCHAR(64) NOT NULL UNIQUE,
              protected_token VARCHAR(3000) NOT NULL, requested_at BIGINT NOT NULL,
              expires_at BIGINT NOT NULL, verified_at BIGINT NULL, mail_status VARCHAR(16) NOT NULL
            );
            """);
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS subscriptions_checkouts (
              reference VARCHAR(36) NOT NULL PRIMARY KEY, user_id INTEGER NOT NULL, plan_id INTEGER NOT NULL,
              amount_minor BIGINT NOT NULL, expires_at BIGINT NOT NULL, session_id VARCHAR(255) NULL UNIQUE,
              checkout_url VARCHAR(1000) NULL, status VARCHAR(16) NOT NULL, subscription_id INTEGER NULL
            );
            """);
    }
}
