namespace KapoorPis.Data;

/// <summary>
/// Database settings injected as a singleton by <c>AddData(...)</c>.
/// The connection-string NAME stays "HRService" to match the legacy config.
/// </summary>
public sealed class DatabaseOptions
{
    public required string ConnectionString { get; init; }

    /// <summary>
    /// Per-command timeout in seconds. The legacy app used effectively no
    /// timeout (Command Timeout=0 / executionTimeout=7200) for heavy payroll
    /// and Excel-import operations; default kept generous but finite.
    /// </summary>
    public int CommandTimeoutSeconds { get; init; } = 300;
}
