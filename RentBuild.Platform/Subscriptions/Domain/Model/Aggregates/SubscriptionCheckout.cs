namespace RentBuild.Platform.Subscriptions.Domain.Model.Aggregates;
/// <summary>Durable test-checkout reservation; its reference is the Stripe idempotency key.</summary>
/// <remarks>RentBuild — DataFlux integration.</remarks>
public sealed class SubscriptionCheckout
{
    public string Reference { get; set; } = Guid.NewGuid().ToString();
    public int UserId
    {
        get; set;
    }
    public int PlanId
    {
        get; set;
    }
    public long AmountMinor
    {
        get; set;
    }
    public DateTimeOffset ExpiresAt { get; set; } = DateTimeOffset.UtcNow.AddHours(1);
    public string? SessionId
    {
        get; set;
    }
    public string? CheckoutUrl
    {
        get; set;
    }
    public string Status { get; set; } = "PENDING";
    public int? SubscriptionId
    {
        get; set;
    }
}
