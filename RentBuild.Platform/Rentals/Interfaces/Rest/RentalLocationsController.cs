using RentBuild.Platform.Shared.Interfaces.Rest;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using RentBuild.Platform.Rentals.Application.Internal.OutboundServices.Acl;
namespace RentBuild.Platform.Rentals.Interfaces.Rest;
/// <summary>Geographic address search scoped to an authenticated rental participant.</summary>
/// <remarks>RentBuild — DataFlux integration.</remarks>
[ApiController, Authorize, Route("api/v1/rentals/{rentalId:int}/locations")]
public sealed class RentalLocationsController(IRentalLocationLookup lookup) : ControllerBase
{
    [Responds(200, 400, 404, 503), HttpGet] public async Task<IActionResult> Lookup(int rentalId, [FromQuery] string address) => Ok(await lookup.Lookup(rentalId, address, Request.Headers.AcceptLanguage.FirstOrDefault() ?? "en"));
}
