using Ghost.Core.Checks;
using Xunit;

namespace Ghost.Core.Tests;

/// <summary>
/// Exposes every check of the ordered core suite as its own xUnit case, so IDEs,
/// filters, TRX reports and coverage see each one. The suite runs once, in order.
/// </summary>
public sealed class CoreCheckTests
{
    private static readonly Lazy<IReadOnlyList<CheckOutcome>> Outcomes = new(CoreChecks.Run);

    public static TheoryData<int, string> Cases()
    {
        var data = new TheoryData<int, string>();
        var outcomes = Outcomes.Value;
        for (var i = 0; i < outcomes.Count; i++) data.Add(i + 1, outcomes[i].Name);
        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Check(int order, string name)
    {
        var outcome = Outcomes.Value[order - 1];
        Assert.Equal(name, outcome.Name);
        Assert.True(outcome.Passed, $"{name}: {outcome.Detail}");
    }

    [Fact]
    public void SuiteIsNotEmpty() => Assert.True(Outcomes.Value.Count >= 257);
}
