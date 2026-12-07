using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using RssReader.Core.Abstractions;

namespace RssReader.Api.Auth;

public sealed class JwtTokenService : IJwtTokenService
{
    private readonly string _secret;
    private readonly TimeSpan _lifetime;

    public JwtTokenService(string secret, TimeSpan lifetime)
    {
        _secret = secret;
        _lifetime = lifetime;
        // Disable claim type mapping so that "sub" stays "sub"
        JwtSecurityTokenHandler.DefaultMapInboundClaims = false;
    }

    public string Issue(long userId, int passwordVersion, TimeSpan? lifetime = null)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_secret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var now = DateTime.UtcNow;
        var exp = now.Add(lifetime ?? _lifetime);
        var token = new JwtSecurityToken(
            issuer: "rss-reader",
            audience: "rss-reader",
            claims: new[]
            {
                new System.Security.Claims.Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
                new System.Security.Claims.Claim("pv", passwordVersion.ToString()),
                new System.Security.Claims.Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            },
            notBefore: now,
            expires: exp,
            signingCredentials: creds);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public long? ValidateAndGetUserId(string token, out int passwordVersion)
    {
        passwordVersion = 0;
        try
        {
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_secret));
            var handler = new JwtSecurityTokenHandler();
            var principal = handler.ValidateToken(token, new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = "rss-reader",
                ValidAudience = "rss-reader",
                IssuerSigningKey = key,
                ClockSkew = TimeSpan.FromSeconds(30)
            }, out _);
            var sub = principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
            if (sub == null) return null;
            var pvClaim = principal.FindFirst("pv")?.Value;
            passwordVersion = pvClaim != null ? int.Parse(pvClaim) : 0;
            return long.Parse(sub);
        }
        catch
        {
            return null;
        }
    }
}