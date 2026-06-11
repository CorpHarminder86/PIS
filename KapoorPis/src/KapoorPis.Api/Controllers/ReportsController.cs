using System.Data;
using KapoorPis.Data.Abstractions;
using KapoorPis.Reporting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KapoorPis.Api.Controllers;

/// <summary>
/// RDLC report endpoints (Phase 5). The .rdlc layouts are reused unchanged;
/// data comes from the frozen report SPs; rendering happens server-side and
/// the Blazor client downloads the PDF/Excel — replacing the WebForms
/// ReportViewer pages.
/// </summary>
[ApiController]
[Route("api/reports")]
[Authorize]
public sealed class ReportsController(ISpExecutor sp, IReportRenderer renderer) : ControllerBase
{
    private readonly ISpExecutor _sp = sp;
    private readonly IReportRenderer _renderer = renderer;

    /// <summary>All deployable report definitions.</summary>
    [HttpGet]
    public IReadOnlyList<string> List() => RdlcReportRenderer.AvailableReports();

    /// <summary>
    /// Proof-of-fidelity report (plan Phase-0 spike / Phase 5 gate):
    /// Absenteeism_Report.rdlc fed by ED_Employee_Absenteeism_Report_All,
    /// exactly as Reports/Absenteeism_Report_Viewer.aspx.cs bound it.
    /// </summary>
    [HttpGet("absenteeism")]
    public async Task<IActionResult> Absenteeism(
        [FromQuery] int compId,
        [FromQuery] int year,
        [FromQuery] int month,
        [FromQuery] int loginEmpId = 0,
        [FromQuery] string divCode = "",
        [FromQuery] string deptCode = "",
        [FromQuery] bool isAll = true,
        [FromQuery] string format = "pdf",
        CancellationToken ct = default)
    {
        var data = await _sp.QueryDataTableAsync("ED_Employee_Absenteeism_Report_All", new
        {
            CompID = compId,
            LoginEmpID = loginEmpId,
            Year = year,
            Month = month,
            DivCode = divCode,
            DeptCode = deptCode,
            IsAll = isAll,
            QryType = "BindGrid"
        }, ct);

        var fmt = format.Equals("excel", StringComparison.OrdinalIgnoreCase)
            ? ReportFormat.Excel
            : ReportFormat.Pdf;

        var bytes = _renderer.Render(
            "Absenteeism_Report",
            new Dictionary<string, DataTable> { ["DataSet1"] = data },
            new Dictionary<string, string>
            {
                ["Year"] = year.ToString(),
                ["Month"] = month.ToString()
            },
            fmt);

        return File(bytes,
            fmt == ReportFormat.Excel
                ? "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
                : "application/pdf",
            $"Absenteeism_{year}_{month:00}.{(fmt == ReportFormat.Excel ? "xlsx" : "pdf")}");
    }
}
