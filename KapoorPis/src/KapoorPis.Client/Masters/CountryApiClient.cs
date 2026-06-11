using System.Net.Http.Json;
using KapoorPis.Client.Auth;
using KapoorPis.Domain.Common;
using KapoorPis.Domain.Masters;

namespace KapoorPis.Client.Masters;

public interface ICountryApi
{
    Task<PagedResult<CountryDto>?> GetAllAsync(int page, int pageSize, string? search, CancellationToken ct = default);
    Task<ApiResult?> CreateAsync(CountryRequest request, CancellationToken ct = default);
    Task<ApiResult?> UpdateAsync(CountryRequest request, CancellationToken ct = default);
    Task<ApiResult?> DeleteAsync(int id, CancellationToken ct = default);
}

public sealed class CountryApiClient(HttpClient http, IAuthTokenProvider tokens)
    : AuthorizedApiClient(http, tokens), ICountryApi
{
    private const string BasePath = "api/masters/countries";

    public async Task<PagedResult<CountryDto>?> GetAllAsync(int page, int pageSize, string? search, CancellationToken ct = default)
    {
        var url = $"{BasePath}?page={page}&pageSize={pageSize}";
        if (!string.IsNullOrWhiteSpace(search))
            url += $"&search={Uri.EscapeDataString(search)}";
        var client = await ClientAsync(ct);
        return await client.GetFromJsonAsync<PagedResult<CountryDto>>(url, ct);
    }

    public async Task<ApiResult?> CreateAsync(CountryRequest request, CancellationToken ct = default)
    {
        var client = await ClientAsync(ct);
        var response = await client.PostAsJsonAsync(BasePath, request, ct);
        return await response.Content.ReadFromJsonAsync<ApiResult>(ct);
    }

    public async Task<ApiResult?> UpdateAsync(CountryRequest request, CancellationToken ct = default)
    {
        var client = await ClientAsync(ct);
        var response = await client.PutAsJsonAsync(BasePath, request, ct);
        return await response.Content.ReadFromJsonAsync<ApiResult>(ct);
    }

    public async Task<ApiResult?> DeleteAsync(int id, CancellationToken ct = default)
    {
        var client = await ClientAsync(ct);
        var response = await client.DeleteAsync($"{BasePath}/{id}", ct);
        return await response.Content.ReadFromJsonAsync<ApiResult>(ct);
    }
}
