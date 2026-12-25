using System.Security.Cryptography;
using System.Text;
using BlazorUITestDesign.Models;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BlazorUITestDesign.Api.Features.Auth;

/// <summary>
/// The key that signs tokens and checks them. One instance for the whole app, so issuing and validating
/// always use the same key (also the random fallback key).
/// </summary>
public sealed class JwtSigningKey
{
    public SymmetricSecurityKey Key { get; }

    public JwtSigningKey(IOptions<AuthOptions> options, ILogger<JwtSigningKey> log)
    {
        var text = options.Value.SigningKey ?? "";
        if (Encoding.UTF8.GetByteCount(text) >= 32)
        {
            Key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(text));
        }
        else
        {
            // HS256 needs at least 256 bits. Rather than refuse to start, use a random key for this run only.
            Key = new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32));
            log.LogWarning("Auth:SigningKey is missing or shorter than 32 characters: using a random key for this run, " +
                           "so issued tokens stop working when the API restarts");
        }
    }
}

/// <summary>Creates the access token after a successful login.</summary>
public sealed class JwtTokenService(IOptions<AuthOptions> options, JwtSigningKey signingKey)
{
    private readonly JsonWebTokenHandler handler = new();

    public LoginResponse Issue(string email)
    {
        var o = options.Value;
        var now = DateTime.UtcNow;
        var expires = now.AddMinutes(o.TokenMinutes);

        var token = handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = o.Issuer,
            Audience = o.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = email,
                [JwtRegisteredClaimNames.Email] = email,
                [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString("N"),
            },
            SigningCredentials = new SigningCredentials(signingKey.Key, SecurityAlgorithms.HmacSha256),
        });

        return new LoginResponse(token, expires, email);
    }
}
