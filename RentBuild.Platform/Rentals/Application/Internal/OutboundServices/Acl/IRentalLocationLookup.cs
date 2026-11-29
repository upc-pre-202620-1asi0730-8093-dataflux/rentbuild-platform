namespace RentBuild.Platform.Rentals.Application.Internal.OutboundServices.Acl;

public sealed record RentalLocation(string FormattedAddress, double Latitude, double Longitude, string PlaceId, string MapsUrl);
public interface IRentalLocationLookup
{
    Task<RentalLocation> Lookup(int rentalId, string address, string language);
}
