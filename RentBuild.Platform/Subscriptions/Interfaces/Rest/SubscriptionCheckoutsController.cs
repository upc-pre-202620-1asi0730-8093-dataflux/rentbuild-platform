using RentBuild.Platform.Shared.Interfaces.Rest;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using RentBuild.Platform.Subscriptions.Application.Internal.OutboundServices;
namespace RentBuild.Platform.Subscriptions.Interfaces.Rest;

public sealed record CreateCheckoutResource(int PlanId);
/// <summary>Authenticated test checkouts and signature-verified provider callbacks.</summary>
/// <remarks>RentBuild — DataFlux integration.</remarks>
[ApiController, Route("api/v1/subscription-checkouts")]
public sealed class SubscriptionCheckoutsController(ICheckoutService checkouts) : ControllerBase
{
    [Responds(200, 400, 403, 404, 409, 503), Authorize, HttpPost] public async Task<IActionResult> Create(CreateCheckoutResource input) => Ok(await checkouts.Create(input.PlanId));
    [Responds(200, 400, 403, 404, 409, 503), Authorize, HttpPost("{reference}/confirm")] public async Task<IActionResult> Confirm(string reference) => Ok(await checkouts.Confirm(reference));
    [Responds(204, 400, 409, 503), AllowAnonymous, HttpPost("webhook"), RequestSizeLimit(65536)]
    public async Task<IActionResult> Webhook()
    {
        using var stream = new MemoryStream();
        await Request.Body.CopyToAsync(stream);
        await checkouts.Webhook(stream.ToArray(), Request.Headers["Stripe-Signature"].FirstOrDefault());
        return NoContent();
    }
}
