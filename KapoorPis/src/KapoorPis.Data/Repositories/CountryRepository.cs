using KapoorPis.Data.Abstractions;
using KapoorPis.Domain.Masters;

namespace KapoorPis.Data.Repositories;

/// <summary>
/// Calls the frozen stored procedure <c>ED_Master_Country_All</c>, switching
/// behaviour with the @QryType discriminator exactly as the legacy BLL did.
/// This is the canonical pattern the code-generator emits for every master.
/// </summary>
public sealed class CountryRepository(ISpExecutor sp) : ICountryRepository
{
    private const string Sproc = "ED_Master_Country_All";
    private readonly ISpExecutor _sp = sp;

    public Task<IReadOnlyList<CountryDto>> GetAllAsync(CancellationToken ct = default) =>
        _sp.QueryAsync<CountryDto>(Sproc, new
        {
            id = 0,
            CounCode = "",
            name = "",
            Nationality = "",
            QryType = "BindGrid",
            CreatedBy = ""
        }, ct);

    public Task<IReadOnlyList<CountryDto>> SearchAsync(string counCode, string name, string nationality, CancellationToken ct = default) =>
        _sp.QueryAsync<CountryDto>(Sproc, new
        {
            id = 0,
            CounCode = counCode,
            name,
            Nationality = nationality,
            QryType = "Search",
            CreatedBy = ""
        }, ct);

    public async Task<bool> ExistsAsync(string name, string counCode, CancellationToken ct = default)
    {
        var rows = await _sp.QueryAsync<CountryDto>(Sproc, new
        {
            id = 0,
            CounCode = counCode,
            name,
            Nationality = "",
            QryType = "CheckExist",
            CreatedBy = ""
        }, ct);
        return rows.Count > 0;
    }

    public Task<int> InsertAsync(CountryRequest request, string createdBy, CancellationToken ct = default) =>
        _sp.ExecuteAsync(Sproc, new
        {
            id = 0,
            CounCode = request.CounCode,
            name = request.Name,
            Nationality = request.Nationality,
            QryType = "Insert",
            CreatedBy = createdBy
        }, ct);

    public Task<int> UpdateAsync(CountryRequest request, string createdBy, CancellationToken ct = default) =>
        _sp.ExecuteAsync(Sproc, new
        {
            id = request.Id,
            CounCode = request.CounCode,
            name = request.Name,
            Nationality = request.Nationality,
            QryType = "Update",
            CreatedBy = createdBy
        }, ct);

    public Task<int> DeleteAsync(int id, string createdBy, CancellationToken ct = default) =>
        _sp.ExecuteAsync(Sproc, new
        {
            id,
            CounCode = "",
            name = "",
            Nationality = "",
            QryType = "Delete",
            CreatedBy = createdBy
        }, ct);
}
