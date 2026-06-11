using System.Data;
using Microsoft.Reporting.NETCore;

namespace KapoorPis.Reporting;

/// <summary>
/// Renders the legacy .rdlc definitions (copied unchanged into Reports/)
/// via Microsoft.Reporting.NETCore — the same engine the Web Forms viewers
/// used, minus the interactive viewer. Mirrors the legacy binding:
///   LocalReport.ReportPath → SetParameters → DataSources.Add("DataSet1", dt).
/// </summary>
public sealed class RdlcReportRenderer : IReportRenderer
{
    private static readonly string ReportsRoot =
        Path.Combine(AppContext.BaseDirectory, "Reports");

    public byte[] Render(
        string reportName,
        IReadOnlyDictionary<string, DataTable> dataSources,
        IReadOnlyDictionary<string, string> parameters,
        ReportFormat format = ReportFormat.Pdf)
    {
        var path = ResolveReportPath(reportName);

        using var report = new LocalReport();
        using var definition = File.OpenRead(path);
        report.LoadReportDefinition(definition);

        foreach (var (name, table) in dataSources)
            report.DataSources.Add(new ReportDataSource(name, table));

        if (parameters.Count > 0)
            report.SetParameters(parameters.Select(p => new ReportParameter(p.Key, p.Value)));

        return report.Render(format switch
        {
            ReportFormat.Excel => "EXCELOPENXML",
            ReportFormat.Word => "WORDOPENXML",
            _ => "PDF"
        });
    }

    /// <summary>Report names exposed to the API (file names without extension).</summary>
    public static IReadOnlyList<string> AvailableReports() =>
        Directory.Exists(ReportsRoot)
            ? [.. Directory.EnumerateFiles(ReportsRoot, "*.rdlc").Select(Path.GetFileNameWithoutExtension).Order()!]
            : [];

    private static string ResolveReportPath(string reportName)
    {
        // Defence against path traversal — the name must resolve inside Reports/.
        var file = Path.GetFileNameWithoutExtension(reportName) + ".rdlc";
        var path = Path.GetFullPath(Path.Combine(ReportsRoot, file));
        if (!path.StartsWith(ReportsRoot, StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
            throw new FileNotFoundException($"Report '{reportName}' not found.", file);
        return path;
    }
}
