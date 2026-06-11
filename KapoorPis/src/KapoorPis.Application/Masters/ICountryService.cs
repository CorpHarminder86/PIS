using KapoorPis.Domain.Common;
using KapoorPis.Domain.Masters;

namespace KapoorPis.Application.Masters;

public interface ICountryService
{
    Task<PagedResult<CountryDto>> GetAllAsync(int page, int pageSize, string? search, CancellationToken ct = default);
    Task<ApiResult> CreateAsync(CountryRequest request, CancellationToken ct = default);
    Task<ApiResult> UpdateAsync(CountryRequest request, CancellationToken ct = default);
    Task<ApiResult> DeleteAsync(int id, CancellationToken ct = default);
}
