using KapoorPis.Client.Auth;
using KapoorPis.Domain.Auth;

namespace KapoorPis.Blazor.Auth;

/// <summary>Orchestrates login/logout from the UI.</summary>
public sealed class AppAuthService(IAuthApi authApi, JwtAuthenticationStateProvider authState)
{
    public async Task<bool> LoginAsync(string username, string password, CancellationToken ct = default)
    {
        var response = await authApi.LoginAsync(new LoginRequest(username, password), ct);
        if (response is null)
            return false;

        await authState.MarkUserAsAuthenticatedAsync(response.Token);
        return true;
    }

    public Task LogoutAsync() => authState.MarkUserAsLoggedOutAsync();
}
