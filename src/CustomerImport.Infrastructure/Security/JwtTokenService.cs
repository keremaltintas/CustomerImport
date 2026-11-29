using System.Security.Claims;
using CustomerImport.Application.Abstractions.Security;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace CustomerImport.Infrastructure.Security;

/// <summary>
/// HS256 ile imzalanmış JWT üretir. Taleplerde (claim) kısa adlar kullanılır: sub, name, role, display_name.
/// </summary>
public sealed class JwtTokenService(IOptions<SecurityOptions> options, TimeProvider time) : ITokenService
{
    public const string NameClaim = "name";
    public const string RoleClaim = "role";
    public const string DisplayNameClaim = "display_name";

    private static readonly JsonWebTokenHandler Handler = new();

    public AccessToken CreateToken(AppUser user)
    {
        var jwt = options.Value.Jwt;
        var now = time.GetUtcNow().UtcDateTime;
        var expiresAt = now.AddMinutes(jwt.ExpiryMinutes);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = expiresAt,
            Subject = new ClaimsIdentity(new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, user.UserName),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
                new Claim(NameClaim, user.UserName),
                new Claim(RoleClaim, user.Role),
                new Claim(DisplayNameClaim, user.DisplayName)
            }),
            SigningCredentials = new SigningCredentials(jwt.CreateSigningKey(), SecurityAlgorithms.HmacSha256)
        };

        return new AccessToken(Handler.CreateToken(descriptor), expiresAt);
    }

    /// <summary>Hem API'nin hem testlerin kullandığı doğrulama parametreleri.</summary>
    public static TokenValidationParameters CreateValidationParameters(JwtOptions jwt) => new()
    {
        ValidateIssuer = true,
        ValidIssuer = jwt.Issuer,
        ValidateAudience = true,
        ValidAudience = jwt.Audience,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = jwt.CreateSigningKey(),
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromMinutes(1),
        NameClaimType = NameClaim,
        RoleClaimType = RoleClaim
    };
}
