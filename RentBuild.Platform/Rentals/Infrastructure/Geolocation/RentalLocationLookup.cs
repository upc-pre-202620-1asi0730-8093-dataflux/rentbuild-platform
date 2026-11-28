using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RentBuild.Platform.Rentals.Domain.Model.Aggregates;
using RentBuild.Platform.Rentals.Application.Internal.OutboundServices.Acl;
using RentBuild.Platform.Shared.Application.OutboundServices;
using RentBuild.Platform.Shared.Domain.Model.Errors;
using RentBuild.Platform.Shared.Infrastructure.Persistence.EntityFrameworkCore.Configuration;
namespace RentBuild.Platform.Rentals.Infrastructure.Geolocation;
/// <summary>Optional address lookup for rental participants; it does not track or store location.</summary>
/// <remarks>RentBuild — DataFlux integration.</remarks>
public sealed class RentalLocationLookup(AppDbContext db, ICurrentActor actor, IHttpClientFactory clients, IConfiguration config, IHostEnvironment environment) : IRentalLocationLookup
{
    public async Task<RentalLocation> Lookup(int rentalId, string address, string language)
    {
        var rental = Rule.Found(await db.Set<Rental>().AsNoTracking().SingleOrDefaultAsync(r => r.Id == rentalId && (r.RentalCompanyUserId == actor.UserId || r.ConstructionUserId == actor.UserId)), "Rental");
        var query = Rule.Text(address, "Address", 300);
        Rule.Require(config.GetValue("Maps:Enabled", false) && !string.IsNullOrWhiteSpace(config["Maps:ApiKey"]), "Geographic search is not configured", ErrorKind.Unavailable, "MAPS_DISABLED");
        var endpoint = environment.IsEnvironment("Testing") ? config["Maps:TestApiUrl"] ?? "https://geocode.googleapis.com/v4/geocode/address" : "https://geocode.googleapis.com/v4/geocode/address";
        using var request = new HttpRequestMessage(HttpMethod.Get, endpoint.TrimEnd('/') + "/" + Uri.EscapeDataString(query) + "?languageCode=" + (language.StartsWith("es", StringComparison.OrdinalIgnoreCase) ? "es" : "en") + "&regionCode=PE");
        request.Headers.Add("X-Goog-Api-Key", config["Maps:ApiKey"]);
        try
        {
            using var client = clients.CreateClient("Maps");
            using var response = await client.SendAsync(request);
            response.EnsureSuccessStatusCode();
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Rule.Require(document.RootElement.TryGetProperty("results", out var results) && results.GetArrayLength() > 0, "No geographic results", ErrorKind.NotFound, "MAPS_NO_RESULTS");
            var result = results[0];
            var location = result.GetProperty("location");
            double lat = location.GetProperty("latitude").GetDouble(), lng = location.GetProperty("longitude").GetDouble();
            Rule.Require(double.IsFinite(lat) && double.IsFinite(lng) && lat >= -90 && lat <= 90 && lng >= -180 && lng <= 180, "Invalid coordinates returned by provider", ErrorKind.Unavailable);
            var formatted = result.GetProperty("formattedAddress").GetString()!;
            var place = result.GetProperty("placeId").GetString()!;
            return new RentalLocation(formatted, lat, lng, place, "https://www.google.com/maps/search/?api=1&query=" + lat.ToString(CultureInfo.InvariantCulture) + "," + lng.ToString(CultureInfo.InvariantCulture) + "&query_place_id=" + Uri.EscapeDataString(place));
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException or KeyNotFoundException) { throw new DomainRuleException("MAPS_PROVIDER", "Geographic search is temporarily unavailable", ErrorKind.Unavailable); }
    }
}
