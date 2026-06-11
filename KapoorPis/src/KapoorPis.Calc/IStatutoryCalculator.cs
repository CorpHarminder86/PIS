namespace KapoorPis.Calc;

/// <summary>
/// Statutory payroll calculators ported from the legacy App_Code
/// (PFCalculation / ESICalculation / LWFCalculation) — the "crown jewels".
/// The math is byte-identical; all I/O goes through <see cref="ICalcSpGateway"/>
/// (frozen stored procedures). Pinned by characterization tests in
/// KapoorPis.Calc.Tests before any behavioural change.
/// </summary>
public interface IStatutoryCalculator
{
    /// <summary>
    /// Legacy <c>Calculation(EmpID, TypID, att, days, DedCompId)</c> of the
    /// respective calculator class, selected via <paramref name="kind"/>.
    /// Returns the statutory deduction value rounded to 2 decimals (the paisa).
    /// </summary>
    Task<decimal> CalculateAsync(
        StatutoryKind kind, int empId, int typeId, int attendance, int days, int dedCompId,
        CancellationToken ct = default);

    /// <summary>Legacy GetCondition — exposed for characterization tests.</summary>
    Task<string> GetConditionAsync(int empId, int condId, int typeId, CancellationToken ct = default);

    /// <summary>Legacy GetCalculation — exposed for characterization tests.</summary>
    Task<string> GetCalculationAsync(
        StatutoryKind kind, int empId, int calcId, int attendance, int days, CancellationToken ct = default);

    /// <summary>Legacy GetNetCalculation — exposed for characterization tests.</summary>
    Task<string> GetNetCalculationAsync(
        int empId, int calcId, int compId, decimal value, CancellationToken ct = default);
}
