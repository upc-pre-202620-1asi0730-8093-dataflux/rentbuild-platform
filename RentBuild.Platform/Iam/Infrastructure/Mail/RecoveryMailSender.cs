using System.Net.Mail;
using RentBuild.Platform.Iam.Application.Internal.OutboundServices;
using RentBuild.Platform.Shared.Domain.Model.Errors;
using RentBuild.Platform.Shared.Infrastructure.Integrations;
namespace RentBuild.Platform.Iam.Infrastructure.Mail;

public sealed class RecoveryMailSender(IConfiguration configuration, MailTransport mail) : IRecoveryMailSender
{
    public bool IsConfigured => mail.IsConfigured;
    public async Task Send(string email, string token)
    {
        var resetPage = configuration["Mail:ResetUrl"] ?? configuration["Smtp:ResetUrl"] ?? "http://127.0.0.1:5173/iam/reset-password";
        var url = resetPage + "?token=" + Uri.EscapeDataString(token);
        try
        {
            await mail.Send(email, "RentBuild - Password recovery", "Use this single-use link within 15 minutes: " + url);
        }
        catch (Exception e) when (e is SmtpException or HttpRequestException or OperationCanceledException)
        {
            throw new DomainRuleException("MAIL_DELIVERY_FAILED", "Recovery mail could not be delivered", ErrorKind.Conflict);
        }
    }
}
