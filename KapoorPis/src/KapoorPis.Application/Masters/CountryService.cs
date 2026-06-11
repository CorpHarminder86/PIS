using FluentValidation;
using KapoorPis.Application.Abstractions;
using KapoorPis.Data.Repositories;
using KapoorPis.Domain.Common;
using KapoorPis.Domain.Masters;

namespace KapoorPis.Application.Masters;

public sealed class CountryService(
    ICountryRepository repository,
    IValidator<CountryRequest> validator,
    IUserContext userContext) : ICountryService
{
    private readonly ICountryRepository _repository = repository;
    private readonly IValidator<CountryRequest> _validator = validator;
    private readonly IUserContext _userContext = userContext;

    public async Task<PagedResult<CountryDto>> GetAllAsync(int page, int pageSize, string? search, CancellationToken ct = default)
    {
        var all = await _repository.GetAllAsync(ct);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            all = all.Where(c =>
                    c.CountryName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    c.CountryCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    (c.Nationality?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false))
                .ToList();
        }

        return PagedResult<CountryDto>.Create(all, page, pageSize);
    }

    public async Task<ApiResult> CreateAsync(CountryRequest request, CancellationToken ct = default)
    {
        var validation = await _validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return ApiResult.Fail(string.Join("; ", validation.Errors.Select(e => e.ErrorMessage)));

        if (await _repository.ExistsAsync(request.Name, request.CounCode, ct))
            return ApiResult.Fail("A country with the same code or name already exists.");

        var rows = await _repository.InsertAsync(request, _userContext.AuditUser, ct);
        return rows > 0
            ? ApiResult.Ok(rows, "Country created.")
            : ApiResult.Fail("Create failed.");
    }

    public async Task<ApiResult> UpdateAsync(CountryRequest request, CancellationToken ct = default)
    {
        var validation = await _validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return ApiResult.Fail(string.Join("; ", validation.Errors.Select(e => e.ErrorMessage)));

        var rows = await _repository.UpdateAsync(request, _userContext.AuditUser, ct);
        return rows > 0
            ? ApiResult.Ok(rows, "Country updated.")
            : ApiResult.Fail("Update failed.");
    }

    public async Task<ApiResult> DeleteAsync(int id, CancellationToken ct = default)
    {
        var rows = await _repository.DeleteAsync(id, _userContext.AuditUser, ct);
        return rows > 0
            ? ApiResult.Ok(rows, "Country deleted.")
            : ApiResult.Fail("Delete failed.");
    }
}
