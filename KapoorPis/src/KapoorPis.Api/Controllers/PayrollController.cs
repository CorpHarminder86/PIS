using KapoorPis.Calc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KapoorPis.Api.Controllers;

/// <summary>
/// Statutory calculation endpoints (Phase 4). Wraps the ported PF/ESI/LWF
/// calculators; all math and data stay in the frozen stored procedures.
/// </summary>
[ApiController]
[Route("api/payroll")]
[Authorize]
public sealed class PayrollController(IStatutoryCalculator calculator) : ControllerBase
{
    private readonly IStatutoryCalculator _calculator = calculator;

    /// <summary>
    /// Legacy Calculation(EmpID, TypID, att, days, DedCompId) of
    /// PFCalculation / ESICalculation / LWFCalculation.
    /// </summary>
    [HttpGet("statutory/{kind}")]
    public async Task<ActionResult<decimal>> Calculate(
        StatutoryKind kind,
        [FromQuery] int empId,
        [FromQuery] int typeId,
        [FromQuery] int attendance,
        [FromQuery] int days,
        [FromQuery] int dedCompId,
        CancellationToken ct = default)
    {
        if (days <= 0)
            return BadRequest("days must be > 0");
        return await _calculator.CalculateAsync(kind, empId, typeId, attendance, days, dedCompId, ct);
    }
}
