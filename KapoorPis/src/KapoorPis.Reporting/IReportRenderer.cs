using System.Data;

namespace KapoorPis.Reporting;

public enum ReportFormat { Pdf, Excel, Word }

/// <summary>
/// Renders an existing legacy <c>.rdlc</c> definition with the supplied
/// datasets + parameters to a byte stream. Implemented in Phase 5 with
/// Microsoft.Reporting.NETCore (reusing the 121+ .rdlc files unchanged).
/// </summary>
public interface IReportRenderer
{
    byte[] Render(
        string reportName,
        IReadOnlyDictionary<string, DataTable> dataSources,
        IReadOnlyDictionary<string, string> parameters,
        ReportFormat format = ReportFormat.Pdf);
}
