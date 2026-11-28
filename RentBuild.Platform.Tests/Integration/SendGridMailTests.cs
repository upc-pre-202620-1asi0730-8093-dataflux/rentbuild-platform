using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using RentBuild.Platform.Iam.Infrastructure.Mail;
using RentBuild.Platform.Shared.Domain.Model.Errors;
using RentBuild.Platform.Shared.Infrastructure.Integrations;
using Xunit;

namespace RentBuild.Platform.Tests.Integration;

public sealed class SendGridMailTests
{
    private static IConfiguration Config(string? key = "unused-local-test-key") => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Mail:Provider"] = "sendgrid",
            ["Mail:ResetUrl"] = "https://rentbuild.example/iam/reset-password",
            ["SendGrid:ApiKey"] = key,
            ["SendGrid:FromEmail"] = "verified-sender@rentbuild.test",
            ["Smtp:Host"] = "mailpit",
            ["Smtp:From"] = "no-reply@rentbuild.test"
        }).Build();

    [Fact]
    public async Task RecoveryUsesSendGridWithPrivateLinksAndTheConfiguredSender()
    {
        var config = Config();
        var handler = new CaptureHandler(HttpStatusCode.Accepted);
        var recovery = new RecoveryMailSender(config, new MailTransport(config, handler));

        await recovery.Send("recipient@rentbuild.test", "local/token");

        Assert.Equal(HttpMethod.Post, handler.Method);
        Assert.Equal("https://api.sendgrid.com/v3/mail/send", handler.Url);
        Assert.Equal("Bearer unused-local-test-key", handler.Authorization);
        using var document = JsonDocument.Parse(handler.Body!);
        var email = document.RootElement;
        Assert.Equal("verified-sender@rentbuild.test", email.GetProperty("from").GetProperty("email").GetString());
        Assert.Equal("recipient@rentbuild.test", email.GetProperty("personalizations")[0].GetProperty("to")[0].GetProperty("email").GetString());
        Assert.Contains("https://rentbuild.example/iam/reset-password?token=local%2Ftoken", email.GetProperty("content")[0].GetProperty("value").GetString());
        Assert.False(email.GetProperty("tracking_settings").GetProperty("click_tracking").GetProperty("enable").GetBoolean());
    }

    [Fact]
    public async Task SendGridRejectionIsReportedAsRecoveryDeliveryFailure()
    {
        var config = Config();
        var handler = new CaptureHandler(HttpStatusCode.Forbidden);
        var recovery = new RecoveryMailSender(config, new MailTransport(config, handler));

        var error = await Assert.ThrowsAsync<DomainRuleException>(() => recovery.Send("recipient@rentbuild.test", "local-token"));
        Assert.Equal("MAIL_DELIVERY_FAILED", error.Code);
    }

    [Fact]
    public void MissingSendGridKeyDoesNotEnableSmtpFallback()
    {
        Assert.False(new MailTransport(Config(null), new CaptureHandler(HttpStatusCode.Accepted)).IsConfigured);
    }

    private sealed class CaptureHandler(HttpStatusCode response) : HttpMessageHandler, IHttpClientFactory
    {
        public HttpMethod? Method { get; private set; }
        public string? Url { get; private set; }
        public string? Authorization { get; private set; }
        public string? Body { get; private set; }

        public HttpClient CreateClient(string name)
        {
            Assert.Equal("SendGrid", name);
            return new HttpClient(this, disposeHandler: false);
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Method = request.Method;
            Url = request.RequestUri?.AbsoluteUri;
            Authorization = request.Headers.Authorization?.ToString();
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(response);
        }
    }
}
