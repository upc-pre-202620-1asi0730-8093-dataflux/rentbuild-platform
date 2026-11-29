using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Mail;

namespace RentBuild.Platform.Shared.Infrastructure.Integrations;

/// <summary>Sends transactional email through the configured provider.</summary>
/// <remarks>RentBuild — DataFlux integration.</remarks>
public sealed class MailTransport(IConfiguration config, IHttpClientFactory clients)
{
    internal const string SendGridClient = "SendGrid";
    private string Provider => config["Mail:Provider"]?.Trim().ToLowerInvariant() ?? "smtp";

    public bool IsConfigured => Provider switch
    {
        "sendgrid" => HasValue("SendGrid:ApiKey") && HasValue("SendGrid:FromEmail"),
        "smtp" => HasValue("Smtp:Host") && HasValue("Smtp:From"),
        _ => false
    };

    public async Task Send(string to, string subject, string body, CancellationToken ct = default)
    {
        if (!IsConfigured)
            throw new InvalidOperationException("Configure the selected email provider and sender.");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        if (Provider == "sendgrid")
            await SendWithSendGrid(to, subject, body, timeout.Token);
        else
            await SendWithSmtp(to, subject, body, timeout.Token);
    }

    private async Task SendWithSendGrid(string to, string subject, string body, CancellationToken ct)
    {
        using var client = clients.CreateClient(SendGridClient);
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.sendgrid.com/v3/mail/send");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config["SendGrid:ApiKey"]!.Trim());
        request.Content = JsonContent.Create(new
        {
            personalizations = new[] { new { to = new[] { new { email = to } } } },
            from = new { email = config["SendGrid:FromEmail"]!.Trim(), name = config["SendGrid:FromName"] ?? "RentBuild" },
            subject,
            content = new[] { new { type = "text/plain", value = body } },
            tracking_settings = new
            {
                click_tracking = new { enable = false, enable_text = false },
                open_tracking = new { enable = false }
            }
        });

        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (response.StatusCode != HttpStatusCode.Accepted)
            throw new HttpRequestException($"SendGrid did not accept the message (HTTP {(int)response.StatusCode}).", null, response.StatusCode);
    }

    private async Task SendWithSmtp(string to, string subject, string body, CancellationToken ct)
    {
        using var smtp = new SmtpClient(config["Smtp:Host"]!, config.GetValue("Smtp:Port", 587))
        {
            EnableSsl = config.GetValue("Smtp:EnableSsl", true)
        };
        if (!string.IsNullOrEmpty(config["Smtp:Username"]))
            smtp.Credentials = new NetworkCredential(config["Smtp:Username"], config["Smtp:Password"]);
        using var mail = new MailMessage(config["Smtp:From"]!, to, subject, body);
        await smtp.SendMailAsync(mail, ct);
    }

    private bool HasValue(string key) => !string.IsNullOrWhiteSpace(config[key]);
}
