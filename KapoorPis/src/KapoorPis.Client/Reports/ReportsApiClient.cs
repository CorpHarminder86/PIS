using System.Net.Http.Json;
using KapoorPis.Client.Auth;

namespace KapoorPis.Client.Reports;

public interface IReportsApi
{
    Task<IReadOnlyList<string>> ListAsync(CancellationToken ct = default);

    /// <summary>Downloads the Absenteeism proof report (Phase 5 gate).</summary>
    Task<(byte[] Bytes, string FileName)> AbsenteeismAsync(
        int compId, int year, int month, string format = "pdf", CancellationToken ct = default);
}

public sealed class ReportsApiClient(HttpClient http, IAuthTokenProvider tokens)
    : AuthorizedApiClient(http, tokens), IReportsApi
{
    public async Task<IReadOnlyList<string>> ListAsync(CancellationToken ct = default)
    {
        var client = await ClientAsync(ct);
        return await client.GetFromJsonAsync<IReadOnlyList<string>>("api/reports", ct) ?? [];
    }

    public async Task<(byte[] Bytes, string FileName)> AbsenteeismAsync(
        int compId, int year, int month, string format = "pdf", CancellationToken ct = default)
    {
        var client = await ClientAsync(ct);
        var url = $"api/reports/absenteeism?compId={compId}&year={year}&month={month}&format={format}";
        var response = await client.GetAsync(url, ct);
        response.EnsureSuccessStatusCode();
        var bytes = await response.Content.ReadAsByteArrayAsync(ct);
        var name = response.Content.Headers.ContentDisposition?.FileNameStar
                   ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"')
                   ?? $"Absenteeism_{year}_{month:00}.{(format == "excel" ? "xlsx" : "pdf")}";
        return (bytes, name);
    }
}
