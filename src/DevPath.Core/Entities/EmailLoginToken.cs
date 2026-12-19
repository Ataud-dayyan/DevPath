namespace DevPath.Core.Entities;

public class EmailLoginToken : BaseEntity
{
    public string Email { get; set; } = string.Empty;
    public string TokenHash { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? UsedAtUtc { get; set; }
    public string? RequestedIp { get; set; }
}
