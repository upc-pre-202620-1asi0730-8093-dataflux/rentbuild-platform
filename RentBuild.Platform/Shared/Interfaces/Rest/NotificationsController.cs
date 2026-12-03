using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RentBuild.Platform.Shared.Application.OutboundServices;
using RentBuild.Platform.Shared.Domain.Model.Errors;
using RentBuild.Platform.Shared.Domain.Model.Notifications;
using RentBuild.Platform.Shared.Infrastructure.Notifications;
using RentBuild.Platform.Shared.Infrastructure.Persistence.EntityFrameworkCore.Configuration;
namespace RentBuild.Platform.Shared.Interfaces.Rest;

/// <summary>Authenticated inbox composition; the recipient always comes from the JWT.</summary>
/// <remarks>RentBuild — DataFlux integration.</remarks>
[ApiController, Authorize, Route("api/v1")]
public sealed class NotificationsController(AppDbContext db, ICurrentActor actor) : ControllerBase
{
    [Responds(200), HttpGet("{inbox:regex(^(iam|profile|inventory|rental|maintenance|subscriptions)-notifications$)}")]
    public async Task<IActionResult> List(string inbox, [FromQuery] int limit = 200)
    {
        var source = Source(inbox);
        int user = actor.UserId;
        var items = await db.Set<NotificationItem>().AsNoTracking()
            .Where(n => n.RecipientId == user && n.Source == source)
            .OrderByDescending(n => n.OccurredAt).ThenByDescending(n => n.Id)
            .Take(Math.Clamp(limit, 1, 500)).ToListAsync();
        return Ok(items.Select(Resource));
    }
    [Responds(200, 404), HttpPatch("{inbox:regex(^(iam|profile|inventory|rental|maintenance|subscriptions)-notifications$)}/{id:long}/read")]
    public async Task<IActionResult> Read(string inbox, long id)
    {
        var source = Source(inbox);
        int user = actor.UserId;
        var item = Rule.Found(await db.Set<NotificationItem>()
            .SingleOrDefaultAsync(n => n.Id == id && n.Source == source && n.RecipientId == user), "Notification");
        item.MarkRead();
        await db.SaveChangesAsync();
        return Ok(Resource(item));
    }
    private object Resource(NotificationItem n)
    {
        var spanish = Request.GetTypedHeaders().AcceptLanguage?.FirstOrDefault()?.Value.Value?.StartsWith("es", StringComparison.OrdinalIgnoreCase) == true;
        var title = NotificationText.Title(n.Type, spanish);
        return new
        {
            n.Id,
            n.ReferenceId,
            n.Type,
            title,
            message = title + (spanish ? " · Referencia #" : " · Reference #") + n.ReferenceId,
            n.OccurredAt,
            read = n.ReadAt.HasValue,
            n.ReadAt,
            n.EmailStatus
        };
    }
    private static string Source(string inbox) => inbox.Split('-')[0] switch { "profile" => "profiles", "rental" => "rentals", var s => s };
}
