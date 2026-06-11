using KapoorPis.Domain.Masters;

namespace KapoorPis.Data.Repositories;

public interface ICountryRepository
{
    Task<IReadOnlyList<CountryDto>> GetAllAsync(CancellationToken ct = default);
    Task<IReadOnlyList<CountryDto>> SearchAsync(string counCode, string name, string nationality, CancellationToken ct = default);
    Task<bool> ExistsAsync(string name, string counCode, CancellationToken ct = default);
    Task<int> InsertAsync(CountryRequest request, string createdBy, CancellationToken ct = default);
    Task<int> UpdateAsync(CountryRequest request, string createdBy, CancellationToken ct = default);
    Task<int> DeleteAsync(int id, string createdBy, CancellationToken ct = default);
}
