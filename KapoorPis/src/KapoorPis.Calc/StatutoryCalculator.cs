using System.Globalization;

namespace KapoorPis.Calc;

public enum StatutoryKind
{
    /// <summary>PFCalculation.cs — component values pro-rated by attendance/days.</summary>
    ProvidentFund,
    /// <summary>ESICalculation.cs — identical flow to PF (pro-rated).</summary>
    Esi,
    /// <summary>LWFCalculation.cs — identical flow except NO attendance pro-rating.</summary>
    Lwf
}

/// <summary>
/// Byte-identical port of the legacy statutory calculators
/// (App_Code/PFCalculation.cs, ESICalculation.cs, LWFCalculation.cs).
/// The three classes were copy-paste clones; the only behavioural difference is
/// that LWF does not pro-rate component/parameter values by attendance/days in
/// GetCalculation. All data access and the final expression evaluation happen
/// in frozen stored procedures via <see cref="ICalcSpGateway"/>.
///
/// Deliberately preserved legacy quirks (do NOT "fix" without a parity rerun):
///  - rows are substituted by SeqNo == i+1 but concatenated in result order;
///  - '~' placeholders are stripped after concatenation;
///  - a "Componant" head value read assumes at least one row (throws otherwise);
///  - IsMatched is never reset across head-condition iterations;
///  - unknown Clause values (e.g. "MasterValue", "Value", "Formula") keep the
///    operand exactly as the SP returned it.
/// </summary>
public sealed class StatutoryCalculator(ICalcSpGateway gateway) : IStatutoryCalculator
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private readonly ICalcSpGateway _gw = gateway;

    /// <summary>Legacy entry point: PFCalculation/ESICalculation/LWFCalculation.Calculation(...).</summary>
    public async Task<decimal> CalculateAsync(
        StatutoryKind kind, int empId, int typeId, int attendance, int days, int dedCompId,
        CancellationToken ct = default)
    {
        decimal result = 0;
        decimal value = 0;
        var isMatched = false;
        var compId = 0;

        var headConds = await _gw.GetCompConditionRowsAsync(dedCompId, ct);
        foreach (var head in headConds)
        {
            var headCondId = head.CondId == "" ? 0 : int.Parse(head.CondId, Inv);
            var headCalcId = head.CalcId;

            var parents = await _gw.GetParentComponentIdsAsync(headCalcId, ct);
            if (parents.Count > 0)
            {
                foreach (var parent in parents)
                {
                    compId = parent;
                    var prConds = await _gw.GetCompConditionRowsAsync(compId, ct);
                    foreach (var pr in prConds)
                    {
                        var condId = pr.CondId == "" ? 0 : int.Parse(pr.CondId, Inv);
                        var calcId = pr.CalcId;

                        var condition = condId != 0
                            ? await GetConditionAsync(empId, condId, typeId, ct)
                            : "(1=1)";
                        var calculation = await GetCalculationAsync(kind, empId, calcId, attendance, days, ct);

                        var fin = await _gw.CheckConditionValueAsync(condition, calculation, ct);
                        if (fin is not null)
                        {
                            value = Math.Round(decimal.Parse(fin, Inv), 2);
                            isMatched = true;
                            break;
                        }
                    }
                    if (isMatched) break;
                }
                if (isMatched)
                {
                    var condition = headCondId != 0
                        ? await GetConditionAsync(empId, headCondId, typeId, ct)
                        : "(1=1)";
                    var calculation = await GetNetCalculationAsync(empId, headCalcId, compId, value, ct);

                    var fin = await _gw.CheckConditionValueAsync(condition, calculation, ct);
                    if (fin is not null)
                    {
                        result = Math.Round(decimal.Parse(fin, Inv), 2);
                        break;
                    }
                }
            }
            else
            {
                var condition = headCondId != 0
                    ? await GetConditionAsync(empId, headCondId, typeId, ct)
                    : "(1=1)";
                var calculation = await GetCalculationAsync(kind, empId, headCalcId, attendance, days, ct);

                var fin = await _gw.CheckConditionValueAsync(condition, calculation, ct);
                if (fin is not null)
                {
                    result = Math.Round(decimal.Parse(fin, Inv), 2);
                    break;
                }
            }
        }

        return result;
    }

    /// <summary>Legacy GetCondition: builds the boolean condition string with operands substituted.</summary>
    public async Task<string> GetConditionAsync(int empId, int condId, int typeId, CancellationToken ct = default)
    {
        var rows = (await _gw.GetConditionRowsAsync(condId, ct)).ToList();
        if (rows.Count == 0) return string.Empty;

        var work = rows.Select(r => r with { }).ToList();
        for (var i = 0; i < work.Count; i++)
        {
            var idx = work.FindIndex(r => r.SeqNo == i + 1);
            if (idx < 0) continue;
            var r = work[idx];

            var operand1 = r.Clause1 switch
            {
                "Formula" => r.Operand1,
                "Componant" => await ComponentValueAsync(empId, r.Operand1, ct),
                "Parameter" => await ParameterValueAsync(r.Operand1, ct),
                "Master" => typeId.ToString(Inv),
                _ => r.Operand1
            };
            // NOTE: legacy Clause2 chain has no "Master" branch — preserved.
            var operand2 = r.Clause2 switch
            {
                "Formula" => r.Operand2,
                "Componant" => await ComponentValueAsync(empId, r.Operand2, ct),
                "Parameter" => await ParameterValueAsync(r.Operand2, ct),
                _ => r.Operand2
            };
            work[idx] = r with { Operand1 = operand1, Operand2 = operand2 };
        }

        var condition = string.Concat(work.Select(r =>
            r.LeftBrac + r.Operand1 + r.Operator + r.Operand2 + r.RightBrac + r.LogicalOper));
        return condition.Replace("~", "");
    }

    /// <summary>Legacy GetCalculation: arithmetic formula string; PF/ESI pro-rate by attendance.</summary>
    public async Task<string> GetCalculationAsync(
        StatutoryKind kind, int empId, int calcId, int attendance, int days, CancellationToken ct = default)
    {
        var prorate = kind != StatutoryKind.Lwf;
        var rows = (await _gw.GetCalculationRowsAsync(calcId, ct)).ToList();
        if (rows.Count == 0) return string.Empty;

        var work = rows.ToList();
        for (var i = 0; i < work.Count; i++)
        {
            var idx = work.FindIndex(r => r.SeqNo == i + 1);
            if (idx < 0) continue;
            var r = work[idx];

            string operand = r.Operand;
            if (r.Clause == "Componant")
            {
                var head = await _gw.GetEmpHeadValueAsync(empId, ToInt(r.Operand), ct)
                           ?? throw new InvalidOperationException("GetEmpHeadValue returned no rows (legacy indexed Rows[0]).");
                operand = head != ""
                    ? RoundedString(decimal.Parse(head, Inv), attendance, days, prorate)
                    : "0";
            }
            else if (r.Clause == "Parameter")
            {
                var val = await _gw.GetParameterValueAsync(ToInt(r.Operand), ct);
                if (val is not null)
                    operand = RoundedString(decimal.Parse(val, Inv), attendance, days, prorate);
            }
            work[idx] = r with { Operand = operand };
        }

        var calculation = string.Concat(work.Select(r => r.LeftBrac + r.Operand + r.RightBrac + r.Operator));
        return calculation.Replace("~", "");
    }

    /// <summary>
    /// Legacy GetNetCalculation: like GetCalculation but the already-computed child
    /// component value is substituted for its component id; never pro-rated.
    /// </summary>
    public async Task<string> GetNetCalculationAsync(
        int empId, int calcId, int compId, decimal value, CancellationToken ct = default)
    {
        var rows = (await _gw.GetCalculationRowsAsync(calcId, ct)).ToList();
        if (rows.Count == 0) return string.Empty;

        var work = rows.ToList();
        for (var i = 0; i < work.Count; i++)
        {
            var idx = work.FindIndex(r => r.SeqNo == i + 1);
            if (idx < 0) continue;
            var r = work[idx];

            string operand = r.Operand;
            if (r.Clause == "Componant")
            {
                if (compId == ToInt(r.Operand))
                {
                    operand = value.ToString(Inv);
                }
                else
                {
                    var head = await _gw.GetEmpHeadValueAsync(empId, ToInt(r.Operand), ct)
                               ?? throw new InvalidOperationException("GetEmpHeadValue returned no rows (legacy indexed Rows[0]).");
                    operand = head != "" ? head : "0";
                }
            }
            else if (r.Clause == "Parameter")
            {
                var val = await _gw.GetParameterValueAsync(ToInt(r.Operand), ct);
                if (val is not null)
                    operand = val;
            }
            work[idx] = r with { Operand = operand };
        }

        var calculation = string.Concat(work.Select(r => r.LeftBrac + r.Operand + r.RightBrac + r.Operator));
        return calculation.Replace("~", "");
    }

    private async Task<string> ComponentValueAsync(int empId, string operand, CancellationToken ct)
    {
        var head = await _gw.GetEmpHeadValueAsync(empId, ToInt(operand), ct)
                   ?? throw new InvalidOperationException("GetEmpHeadValue returned no rows (legacy indexed Rows[0]).");
        return head != "" ? head : "0";
    }

    private async Task<string> ParameterValueAsync(string operand, CancellationToken ct)
    {
        var val = await _gw.GetParameterValueAsync(ToInt(operand), ct);
        return val ?? operand; // no rows → operand untouched (legacy)
    }

    private static string RoundedString(decimal raw, int attendance, int days, bool prorate)
    {
        var value = prorate ? (raw * attendance) / days : raw;
        return Math.Round(value, 2).ToString(Inv);
    }

    /// <summary>Legacy Convert.ToInt32 over operands like "5" or "5.00" never occurs —
    /// component/parameter ids are stored unscaled; Convert.ToInt32("5.00") would have
    /// thrown in the legacy app too. Parse as decimal then truncate to int to be safe
    /// with "5.0000000000000000"-style renderings.</summary>
    private static int ToInt(string s) => (int)decimal.Parse(s, Inv);
}
