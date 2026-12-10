using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using DevPath.Core.Entities;
using Microsoft.IdentityModel.Tokens;

namespace DevPath.Api.Security;

public class JwtTokenService(IConfiguration configuration)
{
    public (string Token, DateTime ExpiresAtUtc) GenerateToken(User user)
    {
        var signingKey = configuration["Jwt:SigningKey"];
        if (string.IsNullOrWhiteSpace(signingKey) || signingKey.Length < 32)
            throw new InvalidOperationException("Jwt:SigningKey must be configured with at least 32 characters.");

        var issuer = configuration["Jwt:Issuer"] ?? "DevPath.Api";
        var audience = configuration["Jwt:Audience"] ?? "DevPath.Client";
        var expirationMinutes = int.TryParse(configuration["Jwt:ExpirationMinutes"], out var mins) ? mins : 10080;

        var expires = DateTime.UtcNow.AddMinutes(expirationMinutes);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Username),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: expires,
            signingCredentials: credentials);

        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
}
