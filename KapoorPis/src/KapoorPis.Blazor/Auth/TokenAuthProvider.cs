using KapoorPis.Client.Auth;

namespace KapoorPis.Blazor.Auth;

/// <summary>Bridges the token store to the API client's bearer handler.</summary>
public sealed class TokenAuthProvider(ITokenStore tokenStore) : IAuthTokenProvider
{
    public Task<string?> GetTokenAsync() => tokenStore.GetTokenAsync();
}
