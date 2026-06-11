using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace KapoorPis.Blazor.Auth;

/// <summary>
/// Builds the Blazor authentication state from the stored JWT. The token is
/// validated server-side by the API; here we only read its claims to drive the
/// UI (menu trimming, AuthorizeView, [Authorize]).
/// </summary>
public sealed class JwtAuthenticationStateProvider(ITokenStore tokenStore) : AuthenticationStateProvider
{
    private static readonly ClaimsPrincipal Anonymous = new(new ClaimsIdentity());
    private readonly ITokenStore _tokenStore = tokenStore;

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        var token = await _tokenStore.GetTokenAsync();
        return new AuthenticationState(BuildPrincipal(token));
    }

    public async Task MarkUserAsAuthenticatedAsync(string token)
    {
        await _tokenStore.SetTokenAsync(token);
        NotifyAuthenticationStateChanged(
            Task.FromResult(new AuthenticationState(BuildPrincipal(token))));
    }

    public async Task MarkUserAsLoggedOutAsync()
    {
        await _tokenStore.ClearAsync();
        NotifyAuthenticationStateChanged(Task.FromResult(new AuthenticationState(Anonymous)));
    }

    private static ClaimsPrincipal BuildPrincipal(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return Anonymous;

        try
        {
            var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
            var jwt = handler.ReadJwtToken(token);
            if (jwt.ValidTo < DateTime.UtcNow)
                return Anonymous;

            var identity = new ClaimsIdentity(jwt.Claims, "jwt", ClaimTypes.Name, ClaimTypes.Role);
            return new ClaimsPrincipal(identity);
        }
        catch
        {
            return Anonymous;
        }
    }
}
