namespace RentBuild.Platform.Subscriptions.Application.Internal.OutboundServices;

public sealed record CheckoutResult(string Reference, string Status, string? CheckoutUrl, int? SubscriptionId);
public interface ICheckoutService
{
    bool Enabled
    {
        get;
    }
    Task<CheckoutResult> Create(int planId);
    Task<CheckoutResult> Confirm(string reference);
    Task Webhook(byte[] payload, string? signature);
}
public sealed record StripeSession(string Id, string Reference, long Amount, string Currency, string Status, string PaymentStatus, bool LiveMode, string Mode, string? Url);
public interface IStripeGateway
{
    bool Enabled
    {
        get;
    }
    Task<StripeSession> Create(string reference, int planId, long amount, DateTimeOffset expiresAt);
    Task<StripeSession> Retrieve(string sessionId);
    Task<StripeSession> Expire(string sessionId);
    string? VerifyWebhook(byte[] payload, string? signature);
}
