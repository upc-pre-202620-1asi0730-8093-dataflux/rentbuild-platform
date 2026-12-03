using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace RentBuild.Platform.Shared.Interfaces.Rest;
/// <summary>Public feature availability only; provider credentials are never returned.</summary>
/// <remarks>RentBuild — DataFlux integration.</remarks>
[ApiController, AllowAnonymous, Route("api/v1/capabilities")]
public sealed class CapabilitiesController(IConfiguration configuration) : ControllerBase
{
    [Responds(200), HttpGet]
    public IActionResult Get() => Ok(new
    {
        verificationRequired = configuration.GetValue("Verification:Required", false),
        stripeEnabled = configuration.GetValue("Stripe:Enabled", false),
        mapsEnabled = configuration.GetValue("Maps:Enabled", false)
    });
}
