namespace KapoorPis.Calc;

/// <summary>
/// I/O edge of the statutory calculators. Every method maps 1:1 to a frozen
/// stored procedure call the legacy App_Code calculators made through the ASMX
/// proxy (HRSC.*) — implemented in KapoorPis.Application over ISpExecutor:
///   GetConditionRows      → ED_PFCalculation_All  @QryType='GetCondition'
///   GetCalculationRows    → ED_PFCalculation_All  @QryType='GetCalculation'
///   GetEmpHeadValue       → ED_PFCalculation_All  @QryType='GetEmpHeadValue'
///   GetParameterValue     → ED_Master_Parameter_All @QryType='GetValue'
///   GetCompConditionRows  → ED_PFCalculation_All  @QryType='GetComponantCondition'
///   GetParentComponentIds → ED_PFCalculation_All  @QryType='GetParentComponant'
///   CheckConditionValue   → ED_Salary_ComponantCondition_checkvalue
/// String values are the invariant-culture rendering of what DataRow[x].ToString()
/// produced in the legacy code (e.g. decimal 1.00 → "1.00").
/// </summary>
public interface ICalcSpGateway
{
    Task<IReadOnlyList<ConditionRow>> GetConditionRowsAsync(int condId, CancellationToken ct = default);
    Task<IReadOnlyList<CalculationRow>> GetCalculationRowsAsync(int calcId, CancellationToken ct = default);

    /// <summary>CompValue of the first row; null when the SP returned no rows.</summary>
    Task<string?> GetEmpHeadValueAsync(int empId, int compId, CancellationToken ct = default);

    /// <summary>Parameter value; null when the SP returned no rows.</summary>
    Task<string?> GetParameterValueAsync(int parameterId, CancellationToken ct = default);

    Task<IReadOnlyList<CompConditionRow>> GetCompConditionRowsAsync(int compId, CancellationToken ct = default);
    Task<IReadOnlyList<int>> GetParentComponentIdsAsync(int calcId, CancellationToken ct = default);

    /// <summary>
    /// Evaluates the condition + calculation in T-SQL (frozen SP). Returns the
    /// computed value as text, or null when the condition was false / no row.
    /// </summary>
    Task<string?> CheckConditionValueAsync(string condition, string calculation, CancellationToken ct = default);
}

/// <summary>Row of QryType='GetCondition' (one term of a boolean condition).</summary>
public sealed record ConditionRow
{
    public int SeqNo { get; init; }
    public string LeftBrac { get; init; } = "";
    public string Clause1 { get; init; } = "";
    public string Operand1 { get; init; } = "";
    public string Operator { get; init; } = "";
    public string Clause2 { get; init; } = "";
    public string Operand2 { get; init; } = "";
    public string RightBrac { get; init; } = "";
    public string LogicalOper { get; init; } = "";
}

/// <summary>Row of QryType='GetCalculation' (one term of an arithmetic formula).</summary>
public sealed record CalculationRow
{
    public int SeqNo { get; init; }
    public string LeftBrac { get; init; } = "";
    public string Clause { get; init; } = "";
    public string Operand { get; init; } = "";
    public string RightBrac { get; init; } = "";
    public string Operator { get; init; } = "";
}

/// <summary>Row of QryType='GetComponantCondition' (CondID may be empty).</summary>
public sealed record CompConditionRow
{
    public string CondId { get; init; } = "";
    public int CalcId { get; init; }
}
