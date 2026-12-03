using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using RentBuild.Platform.Subscriptions.Application.Internal.OutboundServices;
using RentBuild.Platform.Shared.Domain.Model.Errors;
namespace RentBuild.Platform.Subscriptions.Infrastructure.Payment;
/// <summary>Stripe test-mode adapter. Live keys and live sessions are rejected.</summary>
/// <remarks>RentBuild — DataFlux integration.</remarks>
public sealed class StripeGateway(IHttpClientFactory clients, IConfiguration config, IHostEnvironment environment) : IStripeGateway
{
    public bool Enabled => config.GetValue("Stripe:Enabled", false);
    private HttpClient Client()
    {
        Rule.Require(Enabled, "Stripe test checkout is disabled", ErrorKind.Unavailable, "STRIPE_DISABLED");
        var key = config["Stripe:SecretKey"] ?? "";
        Rule.Require(key.StartsWith("sk_test_", StringComparison.Ordinal) || key.StartsWith("rk_test_", StringComparison.Ordinal), "Configure a Stripe test key", ErrorKind.Unavailable);
        var client = clients.CreateClient("Stripe");
        client.BaseAddress = new Uri(environment.IsEnvironment("Testing") ? config["Stripe:TestApiUrl"] ?? "https://api.stripe.com" : "https://api.stripe.com");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);
        return client;
    }
    public async Task<StripeSession> Create(string reference, int planId, long amount, DateTimeOffset expiresAt)
    {
        var webapp = (config["Stripe:WebAppUrl"] ?? "http://localhost:5173").TrimEnd('/');
        Rule.Require(Uri.TryCreate(webapp, UriKind.Absolute, out var uri) && (uri.Scheme == "https" || uri.IsLoopback && uri.Scheme == "http"), "Configure the public webapp URL", ErrorKind.Unavailable);
        var form = new Dictionary<string, string>
        {
            ["mode"] = "payment",
            ["payment_method_types[0]"] = "card",
            ["line_items[0][price_data][currency]"] = "pen",
            ["line_items[0][price_data][product_data][name]"] = "RentBuild monthly plan " + planId,
            ["line_items[0][price_data][unit_amount]"] = amount.ToString(CultureInfo.InvariantCulture),
            ["line_items[0][quantity]"] = "1",
            ["client_reference_id"] = reference,
            ["expires_at"] = expiresAt.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture),
            ["success_url"] = webapp + "/subscriptions/plans?checkout=" + reference,
            ["cancel_url"] = webapp + "/subscriptions/plans?checkout=" + reference
        };
        using var client = Client();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/v1/checkout/sessions") { Content = new FormUrlEncodedContent(form) };
        request.Headers.Add("Idempotency-Key", reference);
        return await Send(client, request);
    }
    public async Task<StripeSession> Retrieve(string sessionId)
    {
        ValidateSessionId(sessionId);
        using var client = Client();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/v1/checkout/sessions/" + sessionId);
        return await Send(client, request);
    }
    public async Task<StripeSession> Expire(string sessionId)
    {
        ValidateSessionId(sessionId);
        using var client = Client();
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/v1/checkout/sessions/{sessionId}/expire");
        try
        {
            return await Send(client, request);
        }
        catch (DomainRuleException e) when (e.Code == "STRIPE_PROVIDER")
        {
            // Stripe can reject expiration if payment or expiration already won the race.
            return await Retrieve(sessionId);
        }
    }
    private static void ValidateSessionId(string sessionId) =>
        Rule.Require(Regex.IsMatch(sessionId, "^cs_test_[A-Za-z0-9_]+$"), "Invalid test session");

    private static async Task<StripeSession> Send(HttpClient client, HttpRequestMessage request)
    {
        try
        {
            using var response = await client.SendAsync(request);
            response.EnsureSuccessStatusCode();
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var d = document.RootElement;
            string? url = d.TryGetProperty("url", out var u) && u.ValueKind == JsonValueKind.String ? u.GetString() : null;
            Rule.Require(url is null || Uri.TryCreate(url, UriKind.Absolute, out var parsed) && parsed.Scheme == "https" && parsed.Host == "checkout.stripe.com", "Invalid checkout URL");
            return new StripeSession(d.GetProperty("id").GetString()!, d.GetProperty("client_reference_id").GetString()!, d.GetProperty("amount_total").GetInt64(), d.GetProperty("currency").GetString()!, d.GetProperty("status").GetString()!, d.GetProperty("payment_status").GetString()!, d.GetProperty("livemode").GetBoolean(), d.GetProperty("mode").GetString()!, url);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException or KeyNotFoundException) { throw new DomainRuleException("STRIPE_PROVIDER", "Stripe test checkout is temporarily unavailable", ErrorKind.Unavailable); }
    }
    public string? VerifyWebhook(byte[] payload, string? signature)
    {
        Rule.Require(Enabled, "Stripe test checkout is disabled", ErrorKind.Unavailable);
        var secret = config["Stripe:WebhookSecret"];
        Rule.Require(!string.IsNullOrEmpty(secret) && signature is not null, "Invalid webhook signature");
        var fields = signature!.Split(',').Select(p => p.Trim().Split('=', 2)).Where(p => p.Length == 2).ToArray();
        var timestamps = fields.Where(p => p[0] == "t").ToArray();
        Rule.Require(timestamps.Length == 1 && long.TryParse(timestamps[0][1], out _), "Invalid webhook signature");
        var timestamp = long.Parse(timestamps[0][1], CultureInfo.InvariantCulture);
        Rule.Require(timestamp >= DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 300 && timestamp <= DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 300, "Expired webhook signature");
        var prefix = Encoding.UTF8.GetBytes(timestamp.ToString(CultureInfo.InvariantCulture) + ".");
        var signed = new byte[prefix.Length + payload.Length];
        prefix.CopyTo(signed, 0);
        payload.CopyTo(signed, prefix.Length);
        var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret!), signed);
        Rule.Require(fields.Any(p => p[0] == "v1" && Regex.IsMatch(p[1], "^[a-fA-F0-9]{64}$") && CryptographicOperations.FixedTimeEquals(expected, Convert.FromHexString(p[1]))), "Invalid webhook signature");
        try
        {
            using var document = JsonDocument.Parse(payload);
            var d = document.RootElement;
            Rule.Require(d.TryGetProperty("livemode", out var live) && live.ValueKind == JsonValueKind.False, "Live webhook rejected");
            var type = d.GetProperty("type").GetString();
            if (type is not ("checkout.session.completed" or "checkout.session.expired" or "checkout.session.async_payment_succeeded"))
                return null;
            var session = d.GetProperty("data").GetProperty("object").GetProperty("id").GetString();
            Rule.Require(session is not null && Regex.IsMatch(session, "^cs_test_[A-Za-z0-9_]+$"), "Invalid webhook session");
            return session;
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { throw new DomainRuleException("INVALID_WEBHOOK", "Invalid webhook payload"); }
    }
}
