using System.Net;
using System.Net.Http.Json;
using Xunit;
namespace RentBuild.Platform.Tests.Integration;

public sealed partial class ApiFlowsTests
{
    [Fact]
    public async Task NotificationsArePrivateLocalizedPersistentAndReadIsIdempotent()
    {
        var owner = await Account("rental_company");
        var other = await Account("construction_company");
        var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/iam-notifications")).StatusCode);
        var inbox = await List(owner.Client, "iam-notifications");
        var item = Assert.Single(inbox)!;
        long id = item["id"]!.GetValue<long>();
        Assert.Equal("Account registered", item["title"]!.GetValue<string>());
        Assert.False(item["read"]!.GetValue<bool>());
        Assert.Equal("SKIPPED", item["emailStatus"]!.GetValue<string>());
        Assert.Single(await List(owner.Client, "profile-notifications"));
        await Send(other.Client, HttpMethod.Patch, $"iam-notifications/{id}/read", null, 404);
        await Send(owner.Client, HttpMethod.Patch, $"profile-notifications/{id}/read", null, 404);
        owner.Client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("es-PE");
        var read = await Send(owner.Client, HttpMethod.Patch, $"iam-notifications/{id}/read");
        Assert.Equal("Cuenta registrada", read["title"]!.GetValue<string>());
        Assert.True(read["read"]!.GetValue<bool>());
        var repeat = await Send(owner.Client, HttpMethod.Patch, $"iam-notifications/{id}/read");
        Assert.Equal(read["readAt"]!.GetValue<string>(), repeat["readAt"]!.GetValue<string>());
        Assert.True((await List(owner.Client, "iam-notifications"))[0]!["read"]!.GetValue<bool>());
        Assert.Equal(HttpStatusCode.NotFound, (await owner.Client.GetAsync("/api/v1/unknown-notifications")).StatusCode);
    }

    [Fact]
    public async Task SixSourcesGenerateAlertsAndFailedCommandsDoNotCreateNotifications()
    {
        var owner = await Account("rental_company");
        var builder = await Account("construction_company");
        await Subscribe(owner.Client, owner.Id);
        Assert.Single(await List(owner.Client, "subscriptions-notifications"));
        var equipment = await Equipment(owner.Client, owner.Id);
        Assert.Single(await List(owner.Client, "inventory-notifications"));
        var profile = (await List(owner.Client, "profiles?userId=" + owner.Id))[0]!.AsObject();
        profile["companyName"] = "Notification QA";
        await Send(owner.Client, HttpMethod.Put, "profiles/" + Id(profile), profile);
        Assert.Equal(2, (await List(owner.Client, "profile-notifications")).Count);
        var request = await Request(builder, owner.Id, Id(equipment));
        Assert.Single(await List(owner.Client, "rental-notifications"));
        Assert.Empty(await List(builder.Client, "rental-notifications"));
        request["status"] = "APPROVED";
        await Send(owner.Client, HttpMethod.Put, "rental-requests/" + Id(request), request);
        var approved = Assert.Single(await List(builder.Client, "rental-notifications"))!;
        Assert.Equal("RentalRequestAPPROVED", approved["type"]!.GetValue<string>());
        await Send(owner.Client, HttpMethod.Put, "rental-requests/" + Id(request), request, 409);
        Assert.Single(await List(builder.Client, "rental-notifications"));
        int rentalId = (await List(owner.Client, "rentals"))[0]!["id"]!.GetValue<int>();
        await Send(owner.Client, HttpMethod.Post, "deliveries", new
        {
            rentalId,
            deliveredAt = DateTimeOffset.UtcNow,
            notes = "QA"
        }, 201);
        await Send(owner.Client, HttpMethod.Post, "equipment-returns", new
        {
            rentalId,
            returnedAt = DateTimeOffset.UtcNow,
            maintenanceRequired = true,
            notes = "QA"
        }, 201);
        Assert.Equal(3, (await List(builder.Client, "rental-notifications")).Count);
        Assert.Single(await List(owner.Client, "maintenance-notifications"));
        Assert.Empty(await List(builder.Client, "maintenance-notifications"));
        var count = (await List(owner.Client, "subscriptions-notifications")).Count;
        await SubscribeFailure();
        Assert.Equal(count, (await List(owner.Client, "subscriptions-notifications")).Count);
        async Task SubscribeFailure() => await Send(owner.Client, HttpMethod.Post, "user-subscriptions", new
        {
            userId = owner.Id,
            planId = 3,
            autoRenew = false
        }, 409);
    }
}
