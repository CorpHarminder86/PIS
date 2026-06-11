using KapoorPis.Application.Masters;
using KapoorPis.Domain.Common;
using KapoorPis.Domain.Masters;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KapoorPis.Api.Controllers;

/// <summary>
/// Country master endpoints — the reference REST surface that the
/// code-generator clones for the remaining masters in Phase 1.
/// </summary>
[ApiController]
[Authorize]
[Route("api/masters/countries")]
public sealed class CountriesController(ICountryService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<CountryDto>>> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        [FromQuery] string? search = null,
        CancellationToken ct = default) =>
        Ok(await service.GetAllAsync(page, pageSize, search, ct));

    [HttpPost]
    public async Task<ActionResult<ApiResult>> Create([FromBody] CountryRequest request, CancellationToken ct)
    {
        var result = await service.CreateAsync(request, ct);
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPut]
    public async Task<ActionResult<ApiResult>> Update([FromBody] CountryRequest request, CancellationToken ct)
    {
        var result = await service.UpdateAsync(request, ct);
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpDelete("{id:int}")]
    public async Task<ActionResult<ApiResult>> Delete(int id, CancellationToken ct)
    {
        var result = await service.DeleteAsync(id, ct);
        return result.Success ? Ok(result) : BadRequest(result);
    }
}
