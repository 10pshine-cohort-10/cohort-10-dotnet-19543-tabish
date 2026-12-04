using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace TaskManagement.Api.Auth;

public sealed class JwtSettings
{
    public required string Issuer { get; init; }
    public required string Audience { get; init; }
    public required SymmetricSecurityKey SigningKey { get; init; }
    public int ExpirationMinutes { get; init; }

    public static JwtSettings Load(IConfiguration configuration)
    {
        var issuer = configuration["Jwt:Issuer"];
        var audience = configuration["Jwt:Audience"];
        var key = Environment.GetEnvironmentVariable("Jwt__SigningKey");
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience))
        {
            throw new InvalidOperationException("Jwt:Issuer and Jwt:Audience are required.");
        }

        const int minimumKeyBytes = 32;
        if (string.IsNullOrWhiteSpace(key) || Encoding.UTF8.GetByteCount(key) < minimumKeyBytes)
        {
            throw new InvalidOperationException("Set Jwt__SigningKey to a random secret of at least 32 bytes.");
        }

        const int maximumExpirationMinutes = 1440;
        if (!int.TryParse(configuration["Jwt:ExpirationMinutes"], out var minutes)
            || minutes < 1 || minutes > maximumExpirationMinutes)
        {
            throw new InvalidOperationException("Jwt:ExpirationMinutes must be between 1 and 1440.");
        }

        return new JwtSettings
        {
            Issuer = issuer,
            Audience = audience,
            SigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
            ExpirationMinutes = minutes
        };
    }
}
