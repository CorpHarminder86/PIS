using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;

namespace KapoorPis.Blazor.Auth;

/// <summary>Persists the JWT in encrypted per-session browser storage.</summary>
public sealed class ProtectedStorageTokenStore(ProtectedSessionStorage storage) : ITokenStore
{
    private const string Key = "pis_token";
    private readonly ProtectedSessionStorage _storage = storage;

    public async Task<string?> GetTokenAsync()
    {
        try
        {
            var result = await _storage.GetAsync<string>(Key);
            return result.Success ? result.Value : null;
        }
        catch
        {
            // Storage isn't reachable (e.g. during prerender) — treat as anonymous.
            return null;
        }
    }

    public async Task SetTokenAsync(string token) => await _storage.SetAsync(Key, token);

    public async Task ClearAsync() => await _storage.DeleteAsync(Key);
}
