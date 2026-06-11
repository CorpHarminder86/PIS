using FluentAssertions;
using KapoorPis.Calc;
using Xunit;

namespace KapoorPis.Calc.Tests;

/// <summary>
/// Characterization tests for the ported statutory calculators. The fixtures
/// reproduce the legacy DataTable flows of PFCalculation/ESICalculation/
/// LWFCalculation over an in-memory gateway, pinning:
///   - condition/calculation string building (brackets, '~' stripping),
///   - operand substitution rules per Clause,
///   - PF/ESI attendance pro-rating vs LWF flat values,
///   - the head/parent component resolution flow of Calculation().
/// </summary>
public sealed class StatutoryCalculatorTests
{
    private sealed class FakeGateway : ICalcSpGateway
    {
        public Dictionary<int, List<ConditionRow>> Conditions { get; } = [];
        public Dictionary<int, List<CalculationRow>> Calculations { get; } = [];
        public Dictionary<(int EmpId, int CompId), string> HeadValues { get; } = [];
        public Dictionary<int, string> Parameters { get; } = [];
        public Dictionary<int, List<CompConditionRow>> CompConditions { get; } = [];
        public Dictionary<int, List<int>> ParentComponents { get; } = [];
        public List<(string Cond, string Calc)> CheckCalls { get; } = [];
        public Func<string, string, string?> CheckResult { get; set; } = (_, _) => null;

        public Task<IReadOnlyList<ConditionRow>> GetConditionRowsAsync(int condId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<ConditionRow>>(Conditions.GetValueOrDefault(condId, []));

        public Task<IReadOnlyList<CalculationRow>> GetCalculationRowsAsync(int calcId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<CalculationRow>>(Calculations.GetValueOrDefault(calcId, []));

        public Task<string?> GetEmpHeadValueAsync(int empId, int compId, CancellationToken ct = default) =>
            Task.FromResult(HeadValues.TryGetValue((empId, compId), out var v) ? v : null);

        public Task<string?> GetParameterValueAsync(int parameterId, CancellationToken ct = default) =>
            Task.FromResult(Parameters.TryGetValue(parameterId, out var v) ? v : null);

        public Task<IReadOnlyList<CompConditionRow>> GetCompConditionRowsAsync(int compId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<CompConditionRow>>(CompConditions.GetValueOrDefault(compId, []));

        public Task<IReadOnlyList<int>> GetParentComponentIdsAsync(int calcId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<int>>(ParentComponents.GetValueOrDefault(calcId, []));

        public Task<string?> CheckConditionValueAsync(string condition, string calculation, CancellationToken ct = default)
        {
            CheckCalls.Add((condition, calculation));
            return Task.FromResult(CheckResult(condition, calculation));
        }
    }

    private static ConditionRow Cond(int seq, string l, string c1, string o1, string op, string c2, string o2, string r, string lo) =>
        new() { SeqNo = seq, LeftBrac = l, Clause1 = c1, Operand1 = o1, Operator = op, Clause2 = c2, Operand2 = o2, RightBrac = r, LogicalOper = lo };

    private static CalculationRow Calc(int seq, string l, string c, string o, string r, string op) =>
        new() { SeqNo = seq, LeftBrac = l, Clause = c, Operand = o, RightBrac = r, Operator = op };

    // ---- GetCondition ----

    [Fact]
    public async Task GetCondition_substitutes_master_component_and_parameter_and_strips_tilde()
    {
        var gw = new FakeGateway();
        gw.Conditions[7] =
        [
            Cond(1, "(", "Master", "1.00", ">=", "MasterValue", "1.00", ")", "AND"),
            Cond(2, "(", "Componant", "501", "<", "Parameter", "33", ")", "~")
        ];
        gw.HeadValues[(13, 501)] = "15000.00";
        gw.Parameters[33] = "21000";
        var sut = new StatutoryCalculator(gw);

        // Master → PFTypID; MasterValue (unknown clause) → operand untouched;
        // Componant → emp head value; Parameter → parameter value; '~' stripped.
        var condition = await sut.GetConditionAsync(13, 7, 2);

        condition.Should().Be("(2>=1.00)AND(15000.00<21000)");
    }

    [Fact]
    public async Task GetCondition_empty_component_value_becomes_zero()
    {
        var gw = new FakeGateway();
        gw.Conditions[7] = [Cond(1, "(", "Componant", "501", "=", "Formula", "99", ")", "~")];
        gw.HeadValues[(13, 501)] = "";
        var sut = new StatutoryCalculator(gw);

        (await sut.GetConditionAsync(13, 7, 1)).Should().Be("(0=99)");
    }

    // ---- GetCalculation: pro-rating ----

    [Fact]
    public async Task GetCalculation_pf_prorates_component_by_attendance()
    {
        var gw = new FakeGateway();
        gw.Calculations[5] =
        [
            Calc(1, "(", "Componant", "501", "", "*"),
            Calc(2, "", "Value", "0.12", ")", "~")
        ];
        gw.HeadValues[(13, 501)] = "15000";
        var sut = new StatutoryCalculator(gw);

        // 15000 * 26 / 30 = 13000.00 — legacy Math.Round(x, 2)
        var calc = await sut.GetCalculationAsync(StatutoryKind.ProvidentFund, 13, 5, 26, 30);

        calc.Should().Be("(13000*0.12)");
    }

    [Fact]
    public async Task GetCalculation_esi_matches_pf_prorating()
    {
        var gw = new FakeGateway();
        gw.Calculations[5] = [Calc(1, "(", "Parameter", "33", ")", "~")];
        gw.Parameters[33] = "10000";
        var sut = new StatutoryCalculator(gw);

        // 10000 * 20 / 30 = 6666.666... → 6666.67 (banker's rounding same here)
        (await sut.GetCalculationAsync(StatutoryKind.Esi, 13, 5, 20, 30)).Should().Be("(6666.67)");
    }

    [Fact]
    public async Task GetCalculation_lwf_does_not_prorate()
    {
        var gw = new FakeGateway();
        gw.Calculations[5] =
        [
            Calc(1, "(", "Componant", "501", "", "*"),
            Calc(2, "", "Value", "0.12", ")", "~")
        ];
        gw.HeadValues[(13, 501)] = "15000";
        var sut = new StatutoryCalculator(gw);

        // LWFCalculation.GetCalculation has no ×att/days — value only rounded.
        var calc = await sut.GetCalculationAsync(StatutoryKind.Lwf, 13, 5, 26, 30);

        calc.Should().Be("(15000*0.12)");
    }

    [Fact]
    public async Task GetCalculation_missing_parameter_keeps_operand()
    {
        var gw = new FakeGateway();
        gw.Calculations[5] = [Calc(1, "", "Parameter", "404", "", "~")];
        var sut = new StatutoryCalculator(gw);

        (await sut.GetCalculationAsync(StatutoryKind.ProvidentFund, 13, 5, 26, 30)).Should().Be("404");
    }

    // ---- GetNetCalculation ----

    [Fact]
    public async Task GetNetCalculation_substitutes_child_value_for_matching_component()
    {
        var gw = new FakeGateway();
        gw.Calculations[9] =
        [
            Calc(1, "(", "Componant", "601", "", "*"),
            Calc(2, "", "Value", "0.12", ")", "~")
        ];
        var sut = new StatutoryCalculator(gw);

        // compId 601 matches → already-computed child value 13000.00 substituted, unrounded/unprorated.
        var calc = await sut.GetNetCalculationAsync(13, 9, 601, 13000.00m);

        calc.Should().Be("(13000.00*0.12)");
    }

    [Fact]
    public async Task GetNetCalculation_nonmatching_component_reads_head_value_without_prorate()
    {
        var gw = new FakeGateway();
        gw.Calculations[9] = [Calc(1, "(", "Componant", "777", ")", "~")];
        gw.HeadValues[(13, 777)] = "5000.50";
        var sut = new StatutoryCalculator(gw);

        (await sut.GetNetCalculationAsync(13, 9, 601, 999m)).Should().Be("(5000.50)");
    }

    // ---- Calculation: head/parent flow ----

    [Fact]
    public async Task Calculate_simple_head_without_parents_uses_1eq1_condition_and_rounds()
    {
        var gw = new FakeGateway();
        gw.CompConditions[100] = [new CompConditionRow { CondId = "", CalcId = 5 }];
        gw.Calculations[5] = [Calc(1, "(", "Value", "1800.005", ")", "~")];
        gw.CheckResult = (cond, calc) => cond == "(1=1)" && calc == "(1800.005)" ? "1800.005" : null;
        var sut = new StatutoryCalculator(gw);

        var result = await sut.CalculateAsync(StatutoryKind.ProvidentFund, 13, 1, 26, 30, 100);

        // Math.Round(1800.005, 2) — .NET banker's rounding → 1800.00 (legacy identical)
        result.Should().Be(1800.00m);
        gw.CheckCalls.Should().HaveCount(1);
    }

    [Fact]
    public async Task Calculate_parent_flow_feeds_child_value_into_net_calculation()
    {
        var gw = new FakeGateway();
        // head component 100 → head calc 9 with parent component 601
        gw.CompConditions[100] = [new CompConditionRow { CondId = "", CalcId = 9 }];
        gw.ParentComponents[9] = [601];
        // parent 601 → calc 5 (basic 15000 prorated)
        gw.CompConditions[601] = [new CompConditionRow { CondId = "", CalcId = 5 }];
        gw.Calculations[5] = [Calc(1, "(", "Componant", "501", ")", "~")];
        gw.HeadValues[(13, 501)] = "15000";
        // head calc 9 multiplies child 601 by 0.12
        gw.Calculations[9] =
        [
            Calc(1, "(", "Componant", "601", "", "*"),
            Calc(2, "", "Value", "0.12", ")", "~")
        ];
        gw.CheckResult = (cond, calc) => calc switch
        {
            "(13000)" => "13000",        // child: 15000*26/30
            "(13000*0.12)" => "1560",    // head net: child value substituted
            _ => null                     // (Math.Round(13000m,2).ToString() == "13000" — decimal scale preserved, like legacy)
        };
        var sut = new StatutoryCalculator(gw);

        var result = await sut.CalculateAsync(StatutoryKind.ProvidentFund, 13, 1, 26, 30, 100);

        result.Should().Be(1560m);
        gw.CheckCalls.Should().HaveCount(2);
        gw.CheckCalls[0].Calc.Should().Be("(13000)");
        gw.CheckCalls[1].Calc.Should().Be("(13000*0.12)");
    }

    [Fact]
    public async Task Calculate_unmatched_conditions_return_zero()
    {
        var gw = new FakeGateway();
        gw.CompConditions[100] = [new CompConditionRow { CondId = "", CalcId = 5 }];
        gw.Calculations[5] = [Calc(1, "(", "Value", "100", ")", "~")];
        gw.CheckResult = (_, _) => null;
        var sut = new StatutoryCalculator(gw);

        (await sut.CalculateAsync(StatutoryKind.Esi, 13, 1, 26, 30, 100)).Should().Be(0m);
    }
}
