namespace RentBuild.Platform.Iam.Domain.Model.Aggregates;
/// <summary>Single-use verification token; only its hash and protected delivery payload persist.</summary>
/// <remarks>RentBuild — DataFlux integration.</remarks>
public sealed class EmailVerification
{
    public int UserId
    {
        get; set;
    }
    public string TokenHash { get; set; } = "";
    public string ProtectedToken { get; set; } = "";
    public DateTimeOffset RequestedAt
    {
        get; set;
    }
    public DateTimeOffset ExpiresAt
    {
        get; set;
    }
    public DateTimeOffset? VerifiedAt
    {
        get; set;
    }
    public string MailStatus { get; set; } = "PENDING";
}
