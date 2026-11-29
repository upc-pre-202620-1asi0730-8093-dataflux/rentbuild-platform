using Microsoft.EntityFrameworkCore;
using RentBuild.Platform.Shared.Domain.Model.Notifications;
using RentBuild.Platform.Iam.Domain.Model.Aggregates;
using RentBuild.Platform.Shared.Infrastructure.Integrations;
using RentBuild.Platform.Shared.Infrastructure.Persistence.EntityFrameworkCore.Configuration;
namespace RentBuild.Platform.Shared.Infrastructure.Notifications;

/// <summary>Delivers rental email after commit.</summary>
/// <remarks>RentBuild — DataFlux integration. Run one worker instance per database.</remarks>
public sealed class NotificationEmailWorker(IServiceScopeFactory scopes, IConfiguration configuration, ILogger<NotificationEmailWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue("Notifications:EmailEnabled", false))
            return;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Deliver(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception e) { logger.LogError(e, "Notification email batch failed"); }
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
            catch (OperationCanceledException) { break; }
        }
    }
    private async Task Deliver(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var mail = scope.ServiceProvider.GetRequiredService<MailTransport>();
        var pending = await db.Set<NotificationItem>().Where(n => n.EmailStatus == "PENDING").OrderBy(n => n.Id).Take(20).ToListAsync(ct);
        foreach (var item in pending)
        {
            item.BeginEmail();
            await db.SaveChangesAsync(ct);
            bool sent = false;
            try
            {
                var user = await db.Set<User>().AsNoTracking().SingleOrDefaultAsync(u => u.Id == item.RecipientId && u.Status == "active", ct);
                if (user is not null)
                {
                    var title = NotificationText.Title(item.Type, true);
                    await mail.Send(user.Email, "RentBuild — " + title,
                        title + " · Referencia #" + item.ReferenceId + "\n" + (configuration["Notifications:WebAppUrl"] ?? ""), ct);
                    sent = true;
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception e) { logger.LogWarning(e, "Notification {Id} email delivery failed", item.Id); }
            item.FinishEmail(sent);
            await db.SaveChangesAsync(ct);
        }
    }
}
