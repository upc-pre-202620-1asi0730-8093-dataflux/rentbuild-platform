using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using RentBuild.Platform.Iam.Domain.Model.Aggregates;
using RentBuild.Platform.Shared.Infrastructure.Integrations;
using RentBuild.Platform.Shared.Infrastructure.Persistence.EntityFrameworkCore.Configuration;
namespace RentBuild.Platform.Iam.Infrastructure.Mail;
/// <summary>Delivers queued verification links only after registration has committed.</summary>
/// <remarks>RentBuild — DataFlux integration.</remarks>
public sealed class VerificationEmailWorker(IServiceScopeFactory scopes, IConfiguration config, ILogger<VerificationEmailWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!config.GetValue("Verification:Required", false))
            return;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var mail = scope.ServiceProvider.GetRequiredService<MailTransport>();
                var protector = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>().CreateProtector("RentBuild.EmailVerification.v1");
                var pending = await db.Set<EmailVerification>().Where(v => v.MailStatus == "PENDING" && v.VerifiedAt == null).Take(20).ToListAsync(ct);
                foreach (var record in pending)
                {
                    record.MailStatus = "SENDING";
                    await db.SaveChangesAsync(ct);
                    try
                    {
                        if (record.ExpiresAt <= DateTimeOffset.UtcNow)
                            throw new InvalidOperationException("Verification link expired before delivery");
                        var user = await db.Set<User>().AsNoTracking().SingleAsync(u => u.Id == record.UserId, ct);
                        var token = protector.Unprotect(record.ProtectedToken);
                        var baseUrl = (config["Verification:WebAppUrl"] ?? config["Notifications:WebAppUrl"] ?? "http://localhost:5173").TrimEnd('/');
                        await mail.Send(user.Email, "RentBuild — Verifica tu correo", baseUrl + "/iam/verify-email?token=" + Uri.EscapeDataString(token), ct);
                        record.MailStatus = "SENT";
                        record.ProtectedToken = "";
                    }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                    catch (Exception e) { record.MailStatus = "FAILED"; logger.LogWarning(e, "Verification email failed for user {Id}", record.UserId); }
                    await db.SaveChangesAsync(ct);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch (Exception e) { logger.LogError(e, "Verification delivery batch failed"); }
            try
            {
                await Task.Delay(2000, ct);
            }
            catch (OperationCanceledException) { break; }
        }
    }
}
