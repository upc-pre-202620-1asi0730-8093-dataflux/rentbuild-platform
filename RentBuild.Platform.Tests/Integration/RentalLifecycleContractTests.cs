using Xunit;
namespace RentBuild.Platform.Tests.Integration;

// Contract the web application relies on: the platform owns the rental lifecycle,
// so rentals change only through approvals, deliveries and returns.
public sealed partial class ApiFlowsTests
{
    async Task<(int Equipment, int Request, int Rental)> ApprovedRental((HttpClient Client, int Id, string Email) owner, (HttpClient Client, int Id, string Email) builder)
    {
        await Subscribe(owner.Client, owner.Id);
        int equipment = Id(await Equipment(owner.Client, owner.Id));
        var request = await Request(builder, owner.Id, equipment);
        request["status"] = "APPROVED";
        await Send(owner.Client, HttpMethod.Put, "rental-requests/" + Id(request), request);
        var rentals = await List(owner.Client, "rentals");
        return (equipment, Id(request), rentals.Single(r => r!["equipmentId"]!.GetValue<int>() == equipment)!["id"]!.GetValue<int>());
    }

    [Fact]
    public async Task RentalsChangeOnlyThroughDeliveriesAndReturns()
    {
        var owner = await Account("rental_company");
        var builder = await Account("construction_company");
        var (equipment, _, rentalId) = await ApprovedRental(owner, builder);

        await Send(owner.Client, HttpMethod.Post, "rentals", new { equipmentId = equipment, status = "CONFIRMED" }, 409);
        var rental = await Send(owner.Client, HttpMethod.Get, "rentals/" + rentalId);
        Assert.Equal("CONFIRMED", rental["status"]!.GetValue<string>());
        rental["status"] = "ACTIVE";
        await Send(owner.Client, HttpMethod.Put, "rentals/" + rentalId, rental, 409);

        await Send(owner.Client, HttpMethod.Post, "deliveries", new { rentalId, deliveredAt = DateTimeOffset.UtcNow, notes = "Delivered" }, 201);
        Assert.Equal("ACTIVE", (await Send(owner.Client, HttpMethod.Get, "rentals/" + rentalId))["status"]!.GetValue<string>());
        Assert.Equal("RENTED", (await Send(owner.Client, HttpMethod.Get, "equipment/" + equipment))["status"]!.GetValue<string>());

        await Send(owner.Client, HttpMethod.Post, "equipment-returns", new { rentalId, returnedAt = DateTimeOffset.UtcNow, notes = "Returned", maintenanceRequired = false }, 201);
        Assert.Equal("COMPLETED", (await Send(owner.Client, HttpMethod.Get, "rentals/" + rentalId))["status"]!.GetValue<string>());
        Assert.Equal("AVAILABLE", (await Send(owner.Client, HttpMethod.Get, "equipment/" + equipment))["status"]!.GetValue<string>());
    }

    static string LimaDay(int offset = 0) =>
        TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow.AddDays(offset), TimeZoneInfo.FindSystemTimeZoneById("America/Lima")).ToString("yyyy-MM-dd");

    async Task<bool> Available(HttpClient c, int equipment) =>
        (await Send(c, HttpMethod.Get, $"equipment/{equipment}/availability?startDate={LimaDay()}&endDate={LimaDay(1)}"))["available"]!.GetValue<bool>();

    [Fact]
    public async Task AvailabilityIsReservedOnApprovalAndReleasedOnReturn()
    {
        var owner = await Account("rental_company");
        var builder = await Account("construction_company");
        await Subscribe(owner.Client, owner.Id);
        int equipment = Id(await Equipment(owner.Client, owner.Id));
        Assert.True(await Available(builder.Client, equipment));

        var request = await Request(builder, owner.Id, equipment);
        request["status"] = "APPROVED";
        await Send(owner.Client, HttpMethod.Put, "rental-requests/" + Id(request), request);
        Assert.False(await Available(builder.Client, equipment));

        int rentalId = (await List(owner.Client, "rentals")).Single(r => r!["equipmentId"]!.GetValue<int>() == equipment)!["id"]!.GetValue<int>();
        await Send(owner.Client, HttpMethod.Post, "deliveries", new { rentalId, deliveredAt = DateTimeOffset.UtcNow, notes = "Delivered" }, 201);
        await Send(owner.Client, HttpMethod.Post, "equipment-returns", new { rentalId, returnedAt = DateTimeOffset.UtcNow, notes = "Returned", maintenanceRequired = false }, 201);
        Assert.True(await Available(builder.Client, equipment));
    }

    [Fact]
    public async Task DeliveryBeforeTheRentalStartsIsRejected()
    {
        var owner = await Account("rental_company");
        var builder = await Account("construction_company");
        await Subscribe(owner.Client, owner.Id);
        int equipment = Id(await Equipment(owner.Client, owner.Id));
        var request = await Send(builder.Client, HttpMethod.Post, "rental-requests", new
        {
            equipmentId = equipment,
            constructionUserId = builder.Id,
            rentalCompanyUserId = owner.Id,
            startDate = DateTimeOffset.UtcNow.AddDays(5),
            endDate = DateTimeOffset.UtcNow.AddDays(7),
            status = "PENDING"
        }, 201);
        request["status"] = "APPROVED";
        await Send(owner.Client, HttpMethod.Put, "rental-requests/" + Id(request), request);
        int rentalId = (await List(owner.Client, "rentals")).Single(r => r!["equipmentId"]!.GetValue<int>() == equipment)!["id"]!.GetValue<int>();

        await Send(owner.Client, HttpMethod.Post, "deliveries", new { rentalId, deliveredAt = DateTimeOffset.UtcNow, notes = "Too early" }, 400);
        Assert.Equal("CONFIRMED", (await Send(owner.Client, HttpMethod.Get, "rentals/" + rentalId))["status"]!.GetValue<string>());
    }

    [Fact]
    public async Task EquipmentReservationsCannotBePatchedDirectly()
    {
        var owner = await Account("rental_company");
        await Subscribe(owner.Client, owner.Id);
        int equipment = Id(await Equipment(owner.Client, owner.Id));
        await Send(owner.Client, HttpMethod.Patch, "equipment/" + equipment, new
        {
            availabilityBlocks = new[] { new { id = 1, startDate = DateTimeOffset.UtcNow, endDate = DateTimeOffset.UtcNow.AddDays(1) } }
        }, 400);
        Assert.Empty((await Send(owner.Client, HttpMethod.Get, "equipment/" + equipment))["availabilityBlocks"]!.AsArray());
    }
}
