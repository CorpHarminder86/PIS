using KapoorPis.Data.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KapoorPis.Api.Controllers;

/// <summary>
/// Mobile self-service API (Phase 6) — replaces MobileService.asmx (47 *M
/// methods). Same JWT as the web client; same frozen SPs the ASMX proxy hit.
/// First slice: the employee/attendance/holiday self-service reads. The
/// remaining *M methods are added from the CodeGen method catalog as the
/// mobile client migrates endpoint-by-endpoint.
/// </summary>
[ApiController]
[Route("api/mobile")]
[Authorize]
public sealed class MobileController(ISpExecutor sp) : ControllerBase
{
    private readonly ISpExecutor _sp = sp;

    /// <summary>Legacy GetAll_EmpAttendanceSummaryM.</summary>
    [HttpGet("attendance/summary")]
    public async Task<IActionResult> AttendanceSummary(
        [FromQuery] string empCode, [FromQuery] string year, [FromQuery] int month, CancellationToken ct = default)
    {
        var rows = await _sp.QueryAsync<dynamic>("ED_Employee_AttendanceTotal_All", new
        {
            EmpCode = empCode,
            Year = year,
            MonthId = month
        }, ct);
        return Ok(rows);
    }

    /// <summary>Legacy GetAll_CompanyHolidayM.</summary>
    [HttpGet("holidays")]
    public async Task<IActionResult> Holidays(
        [FromQuery] int compId, [FromQuery] string year, CancellationToken ct = default)
    {
        var rows = await _sp.QueryAsync<dynamic>("ED_Company_Holiday_All", new
        {
            id = 0,
            CompID = compId,
            Year = year,
            HolTypID = 0,
            HolDate = (DateTime?)null,
            DaysName = "",
            Holiday = "",
            Remarks = "",
            QryType = "BindGrid",
            CreatedBy = ""
        }, ct);
        return Ok(rows);
    }

    /// <summary>Legacy Get_EmployeeDetailM (detail row of the logged-in employee).</summary>
    [HttpGet("employee/{empId:int}")]
    public async Task<IActionResult> Employee(int empId, CancellationToken ct = default)
    {
        var rows = await _sp.QueryAsync<dynamic>("ED_Employee_MasterDetail", new
        {
            EmpId = empId,
            QryType = "BindDetail",
            CreatedBy = ""
        }, ct);
        return rows.Count == 0 ? NotFound() : Ok(rows[0]);
    }
}
