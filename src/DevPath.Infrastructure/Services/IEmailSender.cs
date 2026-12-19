namespace DevPath.Infrastructure.Services;

public sealed class EmailDeliveryException(string message, int statusCode = 502) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

public interface IEmailSender
{
    bool IsLiveProviderConfigured { get; }
    string ActiveProviderName { get; }
    Task SendMagicLinkEmailAsync(string toEmail, string magicLinkUrl, int expiresInMinutes, CancellationToken ct = default);
}
