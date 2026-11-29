namespace RentBuild.Platform.Iam.Application.Internal.OutboundServices;

public interface IEmailVerification
{
    bool Required
    {
        get;
    }
    Task Queue(int userId);
    Task<bool> IsVerified(int userId);
    Task Resend(string email);
    Task Verify(string token, string password);
}
