using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace RentBuild.Platform.Tests.Integration;

public sealed partial class ApiFlowsTests
{
    [Theory]
    [InlineData(2, 14900)]
    [InlineData(3, 24900)]
    public async Task DifferentPlanReplacesAnUnpaidCheckout(int planId, long price)
    {
        using var stripe = new CheckoutStub();
        using var app = StripeApp(stripe);
        using var client = app.CreateClient();
        var account = await Account("rental_company", client);

        await Send(client, HttpMethod.Post, "subscription-checkouts", new { planId = 1 });
        var first = stripe.Sessions.Single();

        await Send(client, HttpMethod.Post, "subscription-checkouts", new { planId = 999 }, 404);
        Assert.Equal("open", first.Status);

        var replacement = await Send(client, HttpMethod.Post, "subscription-checkouts", new { planId });
        var second = Assert.Single(stripe.Sessions, s => s.Id != first.Id);
        Assert.Equal("expired", first.Status);
        Assert.Equal(price, second.Amount);
        Assert.DoesNotContain(await List(client, "user-subscriptions"),
            item => item!["userId"]!.GetValue<int>() == account.Id);

        second.Pay();
        await Send(client, HttpMethod.Post,
            $"subscription-checkouts/{replacement["reference"]}/confirm");
        var active = Assert.Single(await List(client, "user-subscriptions"),
            item => item!["userId"]!.GetValue<int>() == account.Id);
        Assert.Equal(planId, active!["planId"]!.GetValue<int>());
    }

    [Fact]
    public async Task SwitchingRecognizesAConcurrentPaymentInsteadOfOpeningAnotherCheckout()
    {
        using var stripe = new CheckoutStub();
        using var app = StripeApp(stripe);
        using var client = app.CreateClient();
        var account = await Account("rental_company", client);

        await Send(client, HttpMethod.Post, "subscription-checkouts", new { planId = 1 });
        var first = stripe.Sessions.Single();
        first.Pay();

        var error = await Send(client, HttpMethod.Post, "subscription-checkouts",
            new { planId = 2 }, 409);
        Assert.Equal("CHECKOUT_ALREADY_PAID", error["code"]!.GetValue<string>());
        Assert.Single(stripe.Sessions);
        var active = Assert.Single(await List(client, "user-subscriptions"),
            item => item!["userId"]!.GetValue<int>() == account.Id);
        Assert.Equal(1, active!["planId"]!.GetValue<int>());
    }

    private WebApplicationFactory<Program> StripeApp(CheckoutStub stripe) =>
        factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Stripe:Enabled"] = "true",
                    ["Stripe:SecretKey"] = "sk_test_local_checkout_regression",
                    ["Stripe:TestApiUrl"] = "https://stripe.test",
                }));
            builder.ConfigureTestServices(services =>
                services.AddHttpClient("Stripe").ConfigurePrimaryHttpMessageHandler(() => stripe));
        });

    private sealed class CheckoutStub : HttpMessageHandler
    {
        public List<TestSession> Sessions { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path == "/v1/checkout/sessions" && request.Method == HttpMethod.Post)
            {
                var form = QueryHelpers.ParseQuery(await request.Content!.ReadAsStringAsync(cancellationToken));
                var amount = long.Parse(form["line_items[0][price_data][unit_amount]"].ToString(), CultureInfo.InvariantCulture);
                var reference = form["client_reference_id"].ToString();
                var created = new TestSession($"cs_test_{Guid.NewGuid():N}", reference, amount);
                Sessions.Add(created);
                return created.Response();
            }

            var parts = path.Split('/');
            var session = Sessions.Single(s => s.Id == parts[4]);
            if (parts.Length == 6 && parts[5] == "expire" && request.Method == HttpMethod.Post)
            {
                if (session.Status != "open")
                    return new(HttpStatusCode.BadRequest);
                session.Status = "expired";
            }
            return session.Response();
        }
    }

    private sealed class TestSession(string id, string reference, long amount)
    {
        public string Id { get; } = id;
        public long Amount { get; } = amount;
        public string Status { get; set; } = "open";

        public void Pay() => Status = "complete";

        public HttpResponseMessage Response() => new(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new
            {
                id = Id, client_reference_id = reference, amount_total = Amount,
                currency = "pen", status = Status,
                payment_status = Status == "complete" ? "paid" : "unpaid",
                livemode = false, mode = "payment",
                url = Status == "open" ? $"https://checkout.stripe.com/c/pay/{Id}" : null,
            })
        };
    }
}
