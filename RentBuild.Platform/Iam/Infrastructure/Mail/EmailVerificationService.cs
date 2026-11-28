using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using RentBuild.Platform.Iam.Application.Internal.OutboundServices;
using RentBuild.Platform.Iam.Domain.Model.Aggregates;
using RentBuild.Platform.Shared.Domain.Repositories;
using RentBuild.Platform.Shared.Domain.Model.Errors;
using RentBuild.Platform.Shared.Infrastructure.Persistence.EntityFrameworkCore.Configuration;
namespace RentBuild.Platform.Iam.Infrastructure.Mail;
/// <summary>Issues, rotates and consumes private verification tokens inside database transactions.</summary>
/// <remarks>RentBuild — DataFlux integration.</remarks>
public sealed class EmailVerificationService(AppDbContext db, IConfiguration config, IDataProtectionProvider protection, IHashingService hashing, IUnitOfWork work) : IEmailVerification
{
    public bool Required => config.GetValue("Verification:Required", false);
    public Task<bool> IsVerified(int userId) => db.Set<EmailVerification>().AnyAsync(v => v.UserId == userId && v.VerifiedAt != null);
    public async Task Queue(int userId)
    {
        if (!Required)
            return;
        var now = DateTimeOffset.UtcNow;
        var current = await db.Set<EmailVerification>().SingleOrDefaultAsync(v => v.UserId == userId);
        if (current?.VerifiedAt is not null || current is not null && now - current.RequestedAt < TimeSpan.FromSeconds(60))
            return;
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var record = current ?? new EmailVerification { UserId = userId };
        record.TokenHash = Hash(token);
        record.ProtectedToken = protection.CreateProtector("RentBuild.EmailVerification.v1").Protect(token);
        record.RequestedAt = now;
        record.ExpiresAt = now.AddMinutes(30);
        record.MailStatus = "PENDING";
        if (current is null)
            db.Add(record);
    }
    public async Task Resend(string email)
    {
        Rule.Require(Required, "Email verification is disabled", ErrorKind.Unavailable, "VERIFICATION_DISABLED");
        var normalized = new Domain.Model.ValueObjects.EmailAddress(email).Value;
        await work.ExecuteAsync(async () =>
        {
            var user = await db.Set<User>().SingleOrDefaultAsync(u => u.Email == normalized && u.Status == "active");
            if (user is not null)
                await Queue(user.Id);
            return true;
        });
    }
    public async Task Verify(string token, string password)
    {
        Rule.Require(Required, "Email verification is disabled", ErrorKind.Unavailable, "VERIFICATION_DISABLED");
        Rule.Require(!string.IsNullOrWhiteSpace(token) && token.Length == 64 && password is not null && Encoding.UTF8.GetByteCount(password) <= 72, "Invalid verification link or password");
        var hash = Hash(token);
        await work.ExecuteAsync(async () =>
        {
            var record = await db.Set<EmailVerification>().SingleOrDefaultAsync(v => v.TokenHash == hash);
            Rule.Require(record is not null && record.VerifiedAt is null && record.ExpiresAt > DateTimeOffset.UtcNow, "Invalid or expired verification link");
            var user = await db.Set<User>().SingleOrDefaultAsync(u => u.Id == record!.UserId);
            Rule.Require(user is not null && user.Status == "active" && hashing.Verify(password!, user.PasswordHash), "Invalid verification link or password");
            record!.VerifiedAt = DateTimeOffset.UtcNow;
            record.ProtectedToken = "";
            return true;
        });
    }
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
