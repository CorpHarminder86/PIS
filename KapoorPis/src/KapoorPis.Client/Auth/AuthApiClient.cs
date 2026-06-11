using System.Net;
using System.Net.Http.Json;
using KapoorPis.Domain.Auth;

namespace KapoorPis.Client.Auth;

public interface IAuthApi
{
    Task<LoginResponse?> LoginAsync(LoginRequest request, CancellationToken ct = default);
}

public sealed class AuthApiClient(HttpClient http) : IAuthApi
{
    public async Task<LoginResponse?> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var response = await http.PostAsJsonAsync("api/auth/login", request, ct);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            return null;

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<LoginResponse>(ct);
    }
}
