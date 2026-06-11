using System.Globalization;
using KapoorPis.Calc;
using KapoorPis.Data.Abstractions;

namespace KapoorPis.Application.Payroll;

/// <summary>
/// ICalcSpGateway over the frozen stored procedures, mirroring the exact
/// parameter sets of the legacy HRServiceBLL methods (verified against UAT).
/// Values are rendered with the invariant culture so "1.00" round-trips the
/// way DataRow[x].ToString() did in the legacy app.
/// </summary>
public sealed class CalcSpGateway(ISpExecutor sp) : ICalcSpGateway
{
    private const string CalcSp = "ED_PFCalculation_All";
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private readonly ISpExecutor _sp = sp;

    public async Task<IReadOnlyList<ConditionRow>> GetConditionRowsAsync(int condId, CancellationToken ct = default)
    {
        var rows = await _sp.QueryAsync<dynamic>(CalcSp, new
        {
            EmpId = 0, CompId = 0, CondId = condId, CalcId = 0, QryType = "GetCondition"
        }, ct);
        return rows.Select(r => (IDictionary<string, object?>)r).Select(d => new ConditionRow
        {
            SeqNo = Int(d, "SeqNo"),
            LeftBrac = Str(d, "LeftBrac"),
            Clause1 = Str(d, "Clause1"),
            Operand1 = Str(d, "Operand1"),
            Operator = Str(d, "Operator"),
            Clause2 = Str(d, "Clause2"),
            Operand2 = Str(d, "Operand2"),
            RightBrac = Str(d, "RightBrac"),
            LogicalOper = Str(d, "LogicalOper")
        }).ToList();
    }

    public async Task<IReadOnlyList<CalculationRow>> GetCalculationRowsAsync(int calcId, CancellationToken ct = default)
    {
        var rows = await _sp.QueryAsync<dynamic>(CalcSp, new
        {
            EmpId = 0, CompId = 0, CondId = 0, CalcId = calcId, QryType = "GetCalculation"
        }, ct);
        return rows.Select(r => (IDictionary<string, object?>)r).Select(d => new CalculationRow
        {
            SeqNo = Int(d, "SeqNo"),
            LeftBrac = Str(d, "LeftBrac"),
            Clause = Str(d, "Clause"),
            Operand = Str(d, "Operand"),
            RightBrac = Str(d, "RightBrac"),
            Operator = Str(d, "Operator")
        }).ToList();
    }

    public async Task<string?> GetEmpHeadValueAsync(int empId, int compId, CancellationToken ct = default)
    {
        var rows = await _sp.QueryAsync<dynamic>(CalcSp, new
        {
            EmpId = empId, CompId = compId, CondId = 0, CalcId = 0, QryType = "GetEmpHeadValue"
        }, ct);
        if (rows.Count == 0) return null;
        var d = (IDictionary<string, object?>)rows[0];
        return Str(d, "CompValue");
    }

    public async Task<string?> GetParameterValueAsync(int parameterId, CancellationToken ct = default)
    {
        var rows = await _sp.QueryAsync<dynamic>("ED_Master_Parameter_All", new
        {
            id = parameterId,
            Code = "",
            Name = "",
            Descrp = "",
            Type = "",
            Int_Value = 0,
            Dec_Value = 0,
            Date_Value = DateTime.Now,
            Str_Value = "",
            CompCategory = 0,
            QryType = "GetValue",
            CreatedBy = ""
        }, ct);
        if (rows.Count == 0) return null;
        var d = (IDictionary<string, object?>)rows[0];
        return Str(d, "value");
    }

    public async Task<IReadOnlyList<CompConditionRow>> GetCompConditionRowsAsync(int compId, CancellationToken ct = default)
    {
        var rows = await _sp.QueryAsync<dynamic>(CalcSp, new
        {
            EmpId = 0, CompId = compId, CondId = 0, CalcId = 0, QryType = "GetComponantCondition"
        }, ct);
        return rows.Select(r => (IDictionary<string, object?>)r).Select(d => new CompConditionRow
        {
            CondId = Str(d, "CondID"),
            CalcId = Int(d, "CalcID")
        }).ToList();
    }

    public async Task<IReadOnlyList<int>> GetParentComponentIdsAsync(int calcId, CancellationToken ct = default)
    {
        var rows = await _sp.QueryAsync<dynamic>(CalcSp, new
        {
            EmpId = 0, CompId = 0, CondId = 0, CalcId = calcId, QryType = "GetParentComponant"
        }, ct);
        return rows.Select(r => (IDictionary<string, object?>)r).Select(d => Int(d, "CompID")).ToList();
    }

    public async Task<string?> CheckConditionValueAsync(string condition, string calculation, CancellationToken ct = default)
    {
        var rows = await _sp.QueryAsync<dynamic>("ED_Salary_ComponantCondition_checkvalue", new
        {
            Cond = condition,
            Calc = calculation
        }, ct);
        if (rows.Count == 0) return null;
        var d = (IDictionary<string, object?>)rows[0];
        var first = d.Values.FirstOrDefault();
        return first is null ? "" : Convert.ToString(first, Inv) ?? "";
    }

    private static string Str(IDictionary<string, object?> d, string key)
    {
        // Column lookup is case-sensitive in DapperRow; fall back case-insensitively
        // because frozen SPs are inconsistent about casing (SeqNo vs Seqno).
        if (!d.TryGetValue(key, out var v))
        {
            var match = d.Keys.FirstOrDefault(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
            if (match is null) return "";
            v = d[match];
        }
        return v is null ? "" : Convert.ToString(v, Inv) ?? "";
    }

    private static int Int(IDictionary<string, object?> d, string key)
    {
        if (!d.TryGetValue(key, out var v))
        {
            var match = d.Keys.FirstOrDefault(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
            if (match is null) return 0;
            v = d[match];
        }
        return v is null or DBNull ? 0 : Convert.ToInt32(v, Inv);
    }
}
