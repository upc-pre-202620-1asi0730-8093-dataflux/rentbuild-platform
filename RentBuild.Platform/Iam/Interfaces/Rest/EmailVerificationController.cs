using RentBuild.Platform.Shared.Interfaces.Rest;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using RentBuild.Platform.Iam.Application.Internal.OutboundServices;
namespace RentBuild.Platform.Iam.Interfaces.Rest;

public sealed record ResendVerificationResource(string Email);
public sealed record VerifyEmailResource(string Token, string Password);
/// <summary>Anonymous verification endpoints return no tokens or account-existence information.</summary>
/// <remarks>RentBuild — DataFlux integration.</remarks>
[ApiController, AllowAnonymous, Route("api/v1/authentication")]
public sealed class EmailVerificationController(IEmailVerification verification) : ControllerBase
{
    [Responds(202, 400, 503), HttpPost("resend-email-verification")]
    public async Task<IActionResult> Resend(ResendVerificationResource resource)
    {
        await verification.Resend(resource.Email);
        Response.Headers.CacheControl = "no-store";
        return Accepted();
    }
    [Responds(204, 400, 503), HttpPost("verify-email")]
    public async Task<IActionResult> Verify(VerifyEmailResource resource)
    {
        await verification.Verify(resource.Token, resource.Password);
        Response.Headers.CacheControl = "no-store";
        return NoContent();
    }
}
