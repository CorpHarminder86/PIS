using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using KapoorPis.Domain.Auth;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace KapoorPis.Api.Auth;

public sealed class JwtTokenService(IOptions<JwtOptions> options)
{
    private readonly JwtOptions _options = options.Value;

    static JwtTokenService()
    {
        // Write claim types verbatim (e.g. ClaimTypes.Role) instead of mapping
        // them to short JWT names, so the Blazor reader and API validator agree.
        JwtSecurityTokenHandler.DefaultOutboundClaimTypeMap.Clear();
    }

    public LoginResponse CreateToken(UserContextModel user)
    {
        var expires = DateTime.UtcNow.AddMinutes(_options.ExpiryMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.UserId.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(ClaimTypes.Name, user.UserName),
            new(ClaimTypes.Role, user.RoleName),
            new(PisClaims.EmpId, user.EmpId.ToString()),
            new(PisClaims.CompId, user.LoginCompId.ToString()),
            new(PisClaims.DisplayName, user.DisplayName)
        };

        claims.AddRange(user.PageAccess.Select(p => new Claim(PisClaims.Page, p)));
        claims.AddRange(user.SubPageAccess.Select(p => new Claim(PisClaims.SubPage, p)));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.Key));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: expires,
            signingCredentials: creds);

        var jwt = new JwtSecurityTokenHandler().WriteToken(token);
        return new LoginResponse(jwt, expires, user);
    }
}
