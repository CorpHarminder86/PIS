using KapoorPis.Application.Abstractions;
using KapoorPis.Data.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KapoorPis.Api.Controllers;

/// <summary>
/// Employee module (Phase 2 — first slice). Read endpoints return the frozen
/// SPs' rows as dynamic dictionaries (the plan's fallback shape, mirroring the
/// legacy DataTable) until the Employee DTOs are generated/hand-modelled.
/// </summary>
[ApiController]
[Route("api/employees")]
[Authorize]
public sealed class EmployeesController(ISpExecutor sp, IFileStore files) : ControllerBase
{
    private readonly ISpExecutor _sp = sp;
    private readonly IFileStore _files = files;

    /// <summary>Legacy Get_Emp_MasterDetail — full master detail of one employee.</summary>
    [HttpGet("{empId:int}")]
    public async Task<IActionResult> Detail(int empId, CancellationToken ct = default)
    {
        var rows = await _sp.QueryAsync<dynamic>("ED_Employee_MasterDetail", new
        {
            EmpId = empId,
            QryType = "BindDetail",
            CreatedBy = ""
        }, ct);
        return rows.Count == 0 ? NotFound() : Ok(rows[0]);
    }

    /// <summary>Legacy GetAll_EmpAttendanceSummary — monthly attendance totals.</summary>
    [HttpGet("{empCode}/attendance-summary")]
    public async Task<IActionResult> AttendanceSummary(
        string empCode, [FromQuery] string year, [FromQuery] int month, CancellationToken ct = default)
    {
        var rows = await _sp.QueryAsync<dynamic>("ED_Employee_AttendanceTotal_All", new
        {
            EmpCode = empCode,
            Year = year,
            MonthId = month
        }, ct);
        return Ok(rows);
    }

    /// <summary>Streams an employee photo/document from the file store (legacy "~/EmployeePhoto/…" keys).</summary>
    [HttpGet("files")]
    public async Task<IActionResult> GetFile([FromQuery] string key, CancellationToken ct = default)
    {
        var stream = await _files.OpenReadAsync(key, ct);
        if (stream is null) return NotFound();
        var ext = Path.GetExtension(key).ToLowerInvariant();
        var contentType = ext switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".pdf" => "application/pdf",
            _ => "application/octet-stream"
        };
        return File(stream, contentType);
    }
}
