using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace DevPath.Infrastructure.Services;

public sealed class EmailDeliveryService(
    HttpClient httpClient,
    IConfiguration configuration,
    ILogger<EmailDeliveryService> logger) : IEmailSender
{
    private string? GetSetting(string configKey, string envKey)
    {
        var val = configuration[configKey];
        if (!string.IsNullOrWhiteSpace(val)) return val.Trim();
        val = Environment.GetEnvironmentVariable(envKey);
        return string.IsNullOrWhiteSpace(val) ? null : val.Trim();
    }

    private string? WebhookUrl => GetSetting("Email:WebhookUrl", "EMAIL_WEBHOOK_URL");
    private string? WebhookSecret => GetSetting("Email:WebhookSecret", "EMAIL_WEBHOOK_SECRET");
    private string? BrevoApiKey => GetSetting("Email:BrevoApiKey", "BREVO_API_KEY");
    private string? ResendApiKey => GetSetting("Email:ResendApiKey", "RESEND_API_KEY");
    private string? ExplicitProvider => GetSetting("Email:Provider", "EMAIL_PROVIDER");
    private string FromAddress => GetSetting("Email:FromAddress", "EMAIL_FROM") ?? "onboarding@resend.dev";
    private string FromName => GetSetting("Email:FromName", "EMAIL_FROM_NAME") ?? "DAYRO Academy";

    public string ActiveProviderName
    {
        get
        {
            if (string.Equals(ExplicitProvider, "Webhook", StringComparison.OrdinalIgnoreCase) && WebhookUrl is not null)
                return "Webhook";
            if (string.Equals(ExplicitProvider, "Brevo", StringComparison.OrdinalIgnoreCase) && BrevoApiKey is not null)
                return "Brevo";
            if (string.Equals(ExplicitProvider, "Resend", StringComparison.OrdinalIgnoreCase) && ResendApiKey is not null)
                return "Resend";
            if (WebhookUrl is not null) return "Webhook";
            if (BrevoApiKey is not null) return "Brevo";
            if (ResendApiKey is not null) return "Resend";
            return "LocalConsole";
        }
    }

    public bool IsLiveProviderConfigured => ActiveProviderName is "Webhook" or "Brevo" or "Resend";

    public async Task SendMagicLinkEmailAsync(string toEmail, string magicLinkUrl, int expiresInMinutes, CancellationToken ct = default)
    {
        const string subject = "Your DAYRO Academy sign-in link";
        var html = BuildHtmlBody(magicLinkUrl, expiresInMinutes);
        var text = BuildTextBody(magicLinkUrl, expiresInMinutes);

        switch (ActiveProviderName)
        {
            case "Webhook":
                await SendViaWebhookAsync(toEmail, subject, html, text, ct);
                return;

            case "Brevo":
                await SendViaBrevoAsync(toEmail, subject, html, text, ct);
                return;

            case "Resend":
                await SendViaResendAsync(toEmail, subject, html, text, ct);
                return;

            default:
                logger.LogInformation(
                    "[DAYRO Academy Dev Email] Magic sign-in link for {Email} (expires in {Minutes}m): {Url}",
                    toEmail, expiresInMinutes, magicLinkUrl);
                return;
        }
    }

    private async Task SendViaWebhookAsync(string toEmail, string subject, string html, string text, CancellationToken ct)
    {
        if (!Uri.TryCreate(WebhookUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            throw new EmailDeliveryException(
                "EMAIL_WEBHOOK_URL must be a valid HTTPS URL.",
                (int)HttpStatusCode.ServiceUnavailable);
        }

        using var req = new HttpRequestMessage(HttpMethod.Post, uri);
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        req.Content = JsonContent.Create(new
        {
            secret = WebhookSecret ?? string.Empty,
            to = toEmail,
            fromName = FromName,
            subject,
            html,
            text
        });

        using var res = await httpClient.SendAsync(req, ct);
        var body = await res.Content.ReadAsStringAsync(ct);

        if (!res.IsSuccessStatusCode)
        {
            logger.LogError("Webhook email delivery failed ({Status}): {Body}", (int)res.StatusCode, body);
            throw new EmailDeliveryException(
                "Could not deliver the sign-in email right now. Please try again in a moment.",
                (int)HttpStatusCode.BadGateway);
        }

        // Google Apps Script always returns HTTP 200 even when our script returns {"ok":false,"error":"..."}
        if (!string.IsNullOrWhiteSpace(body) && body.TrimStart().StartsWith('{'))
        {
            try
            {
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("ok", out var okProp) && okProp.ValueKind == JsonValueKind.False)
                {
                    var err = doc.RootElement.TryGetProperty("error", out var errProp) ? errProp.GetString() : "unknown error";
                    logger.LogError("Webhook email script rejected request: {Error}", err);
                    throw new EmailDeliveryException(
                        "Could not deliver the sign-in email right now. Check your webhook secret and script deployment.",
                        (int)HttpStatusCode.BadGateway);
                }
            }
            catch (JsonException)
            {
                // Non-JSON 200 response — ignore
            }
        }
    }

    private async Task SendViaBrevoAsync(string toEmail, string subject, string html, string text, CancellationToken ct)
    {
        if (string.Equals(FromAddress, "onboarding@resend.dev", StringComparison.OrdinalIgnoreCase))
        {
            throw new EmailDeliveryException(
                "EMAIL_FROM must be set to a verified Brevo sender address.",
                (int)HttpStatusCode.ServiceUnavailable);
        }

        using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.brevo.com/v3/smtp/email");
        req.Headers.Add("api-key", BrevoApiKey!);
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        req.Content = JsonContent.Create(new
        {
            sender = new { name = FromName, email = FromAddress },
            to = new[] { new { email = toEmail } },
            subject,
            htmlContent = html,
            textContent = text
        });

        using var res = await httpClient.SendAsync(req, ct);
        if (!res.IsSuccessStatusCode)
        {
            var body = await res.Content.ReadAsStringAsync(ct);
            logger.LogError("Brevo email delivery failed ({Status}): {Body}", (int)res.StatusCode, body);
            var isIpBlocked = body.Contains("unrecognised IP", StringComparison.OrdinalIgnoreCase) ||
                              body.Contains("unrecognized IP", StringComparison.OrdinalIgnoreCase) ||
                              body.Contains("authorized_ips", StringComparison.OrdinalIgnoreCase);
            throw new EmailDeliveryException(
                isIpBlocked
                    ? "Email provider blocked this server IP. Disable IP blocking in Brevo (Security -> Authorized IPs) and try again."
                    : "Could not deliver the sign-in email right now. Please try again in a moment.",
                (int)HttpStatusCode.BadGateway);
        }
    }

    private async Task SendViaResendAsync(string toEmail, string subject, string html, string text, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.resend.com/emails");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ResendApiKey!);
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        req.Content = JsonContent.Create(new
        {
            from = $"{FromName} <{FromAddress}>",
            to = new[] { toEmail },
            subject,
            html,
            text
        });

        using var res = await httpClient.SendAsync(req, ct);
        if (!res.IsSuccessStatusCode)
        {
            var body = await res.Content.ReadAsStringAsync(ct);
            logger.LogError("Resend email delivery failed ({Status}): {Body}", (int)res.StatusCode, body);
            throw new EmailDeliveryException(
                "Could not deliver the sign-in email right now. Please try again in a moment.",
                (int)HttpStatusCode.BadGateway);
        }
    }

    private static string BuildTextBody(string magicLinkUrl, int expiresInMinutes) =>
        $"""
        DAYRO Academy — Sign In

        Click the link below to confirm your email and sign in to DAYRO Academy:

        {magicLinkUrl}

        This link expires in {expiresInMinutes} minutes and can only be used once.
        If you didn't request this link, you can safely ignore this email.
        """;

    private static string BuildHtmlBody(string magicLinkUrl, int expiresInMinutes)
    {
        var safeUrl = WebUtility.HtmlEncode(magicLinkUrl);
        return $"""
        <!DOCTYPE html>
        <html lang="en">
        <body style="margin:0;padding:32px 16px;background-color:#f7f6f2;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Helvetica,Arial,sans-serif;color:#0f172a;">
          <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="max-width:520px;margin:0 auto;background:#ffffff;border:1px solid #e2e8f0;border-top:3px solid #5b9cf6;border-radius:8px;">
            <tr>
              <td style="padding:28px 32px;">
                <div style="margin:0 0 18px;font-size:13px;letter-spacing:0.08em;color:#0f172a;">
                  <strong style="font-weight:800;">DAYRO</strong> <span style="font-weight:400;color:#475569;">ACADEMY</span>
                </div>
                <h1 style="margin:0 0 12px;font-size:20px;font-weight:600;letter-spacing:-0.02em;color:#0f172a;">Confirm your sign-in</h1>
                <p style="margin:0 0 22px;font-size:14.5px;line-height:1.6;color:#475569;">
                  Click the button below to verify your email address and open your learning workspace. No password needed.
                </p>
                <a href="{safeUrl}" style="display:inline-block;padding:11px 22px;background-color:#0f172a;color:#ffffff;text-decoration:none;border-radius:6px;font-size:14px;font-weight:600;">
                  Confirm &amp; Sign In &rarr;
                </a>
                <p style="margin:22px 0 8px;font-size:12.5px;line-height:1.5;color:#64748b;">
                  This single-use link expires in <strong>{expiresInMinutes} minutes</strong>. If the button doesn't open, paste this link into your browser:
                </p>
                <p style="margin:0 0 20px;font-size:12px;word-break:break-all;color:#2563eb;">{safeUrl}</p>
                <hr style="border:none;border-top:1px solid #e2e8f0;margin:20px 0 14px;" />
                <p style="margin:0;font-size:11.5px;color:#94a3b8;">
                  If you didn't request this email, you can safely ignore it.
                </p>
              </td>
            </tr>
          </table>
        </body>
        </html>
        """;
    }
}
