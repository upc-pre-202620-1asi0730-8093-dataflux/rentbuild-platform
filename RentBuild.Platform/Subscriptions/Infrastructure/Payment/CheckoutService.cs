using Microsoft.EntityFrameworkCore;
using RentBuild.Platform.Subscriptions.Application.Internal.OutboundServices;
using RentBuild.Platform.Subscriptions.Domain.Model.Aggregates;
using RentBuild.Platform.Shared.Application.OutboundServices;
using RentBuild.Platform.Shared.Domain.Repositories;
using RentBuild.Platform.Shared.Domain.Model.Errors;
using RentBuild.Platform.Shared.Infrastructure.Persistence.EntityFrameworkCore.Configuration;
namespace RentBuild.Platform.Subscriptions.Infrastructure.Payment;
/// <summary>Reserves a durable reference before provider calls and activates only verified paid sessions.</summary>
/// <remarks>RentBuild — DataFlux integration.</remarks>
public sealed class CheckoutService(AppDbContext db, IStripeGateway stripe, ICurrentActor actor, IUnitOfWork work) : ICheckoutService
{
    public bool Enabled => stripe.Enabled;
    private void Available() => Rule.Require(Enabled, "Stripe test checkout is disabled", ErrorKind.Unavailable, "STRIPE_DISABLED");
    private static CheckoutResult Result(SubscriptionCheckout c) => new(c.Reference, c.Status, c.Status == "PENDING" ? c.CheckoutUrl : null, c.SubscriptionId);
    public async Task<CheckoutResult> Create(int planId)
    {
        Available();
        actor.RequireRole("rental_company");
        int owner = actor.UserId;
        var reserved = await Reserve(owner, planId);
        if (reserved.PlanId != planId)
        {
            Rule.Require(reserved.SessionId is not null, "Previous checkout is still being prepared", ErrorKind.Conflict, "CHECKOUT_PENDING");
            var previous = await Reconcile(reserved.Reference, await stripe.Expire(reserved.SessionId!), owner);
            Rule.Require(previous.Status != "PAID", "The previous checkout was already paid", ErrorKind.Conflict, "CHECKOUT_ALREADY_PAID");
            Rule.Require(previous.Status == "EXPIRED", "The previous checkout is still pending", ErrorKind.Conflict, "CHECKOUT_PENDING");

            reserved = await Reserve(owner, planId);
            Rule.Require(reserved.PlanId == planId, "Another checkout is already pending", ErrorKind.Conflict, "CHECKOUT_PENDING");
        }
        StripeSession session;
        if (reserved.SessionId is null)
        {
            Rule.Require(reserved.ExpiresAt > DateTimeOffset.UtcNow.AddMinutes(30), "Pending checkout needs reconciliation before a retry", ErrorKind.Conflict);
            session = await stripe.Create(reserved.Reference, reserved.PlanId, reserved.AmountMinor, reserved.ExpiresAt);
        }
        else
            session = await stripe.Retrieve(reserved.SessionId);
        return await Reconcile(reserved.Reference, session, owner);
    }
    private Task<SubscriptionCheckout> Reserve(int owner, int planId) => work.ExecuteAsync(async () =>
    {
        var now = DateTimeOffset.UtcNow;
        var plan = Rule.Found(await db.Set<SubscriptionPlan>().FindAsync(planId), "Plan");
        Rule.Require(plan.Status == "ACTIVE", "Inactive plan");
        Rule.Require(!await db.Set<UserSubscription>().AnyAsync(s => s.UserId == owner && s.Status == "ACTIVE" && s.EndDate > now), "An active subscription already exists", ErrorKind.Conflict);
        var pending = await db.Set<SubscriptionCheckout>().AsNoTracking().SingleOrDefaultAsync(c => c.UserId == owner && c.Status == "PENDING");
        if (pending is not null)
            return pending;

        var checkout = new SubscriptionCheckout { UserId = owner, PlanId = planId, AmountMinor = checked((long)decimal.Round(plan.PriceAmount * 100, 0)) };
        db.Add(checkout);
        return checkout;
    });
    public async Task<CheckoutResult> Confirm(string reference)
    {
        Available();
        actor.RequireRole("rental_company");
        var checkout = Rule.Found(await db.Set<SubscriptionCheckout>().AsNoTracking().SingleOrDefaultAsync(c => c.Reference == reference && c.UserId == actor.UserId), "Checkout");
        if (checkout.Status != "PENDING")
            return Result(checkout);
        Rule.Require(checkout.SessionId is not null, "Checkout session is not ready", ErrorKind.Conflict);
        return await Reconcile(reference, await stripe.Retrieve(checkout.SessionId!), actor.UserId);
    }
    public async Task Webhook(byte[] payload, string? signature)
    {
        Available();
        var sessionId = stripe.VerifyWebhook(payload, signature);
        if (sessionId is null)
            return;
        var session = await stripe.Retrieve(sessionId);
        var checkout = await db.Set<SubscriptionCheckout>().AsNoTracking().SingleOrDefaultAsync(c => c.Reference == session.Reference);
        if (checkout is not null)
            await Reconcile(checkout.Reference, session, checkout.UserId);
    }
    private Task<CheckoutResult> Reconcile(string reference, StripeSession session, int owner) => work.ExecuteAsync(async () =>
    {
        var now = DateTimeOffset.UtcNow;
        var c = Rule.Found(await db.Set<SubscriptionCheckout>().SingleOrDefaultAsync(c => c.Reference == reference && c.UserId == owner), "Checkout");
        Rule.Require(!session.LiveMode && session.Mode == "payment" && session.Reference == c.Reference && session.Amount == c.AmountMinor && session.Currency == "pen" && session.Id.StartsWith("cs_test_", StringComparison.Ordinal) && (c.SessionId is null || c.SessionId == session.Id), "Checkout provider data does not match the reserved plan");
        if (c.Status != "PENDING")
            return Result(c);
        c.SessionId = session.Id;
        c.CheckoutUrl = session.Url;
        if (session.Status == "expired")
            c.Status = "EXPIRED";
        else if (session.Status == "complete" && session.PaymentStatus == "paid")
        {
            Rule.Require(!await db.Set<UserSubscription>().AnyAsync(s => s.UserId == owner && s.Status == "ACTIVE" && s.EndDate > now), "An active subscription already exists", ErrorKind.Conflict);
            var subscription = new UserSubscription(owner, c.PlanId, DateTimeOffset.UtcNow, false);
            db.Add(subscription);
            await work.FlushAsync();
            c.SubscriptionId = subscription.Id;
            c.Status = "PAID";
        }
        return Result(c);
    });
}
