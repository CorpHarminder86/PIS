using FluentAssertions;
using Xunit;

namespace KapoorPis.Calc.Tests;

/// <summary>
/// Placeholder so the test harness builds and runs. In Phase 4 this project
/// holds the characterization tests that pin PF/ESI/LWF + formula-engine
/// outputs against the legacy results BEFORE the calculators are ported.
/// </summary>
public class SmokeTests
{
    [Fact]
    public void Harness_Works()
    {
        var sum = 2 + 2;
        sum.Should().Be(4);
    }
}
