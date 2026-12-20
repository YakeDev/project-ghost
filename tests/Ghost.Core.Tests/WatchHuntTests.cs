using Ghost.Core.Station;
using Xunit;

namespace Ghost.Core.Tests;

public sealed class WatchHuntTests
{
    [Fact]
    public void NightWatchIsDeterministicBalancedAndEndsAfterThreeMistakes()
    {
        var a = Enumerable.Range(0, 60).Select(i => NightWatch.Generate(9, i)).ToArray();
        var b = Enumerable.Range(0, 60).Select(i => NightWatch.Generate(9, i)).ToArray();
        Assert.Equal(a.Select(c => c.Title + c.Truth), b.Select(c => c.Title + c.Truth));
        Assert.InRange(a.Count(c => c.Truth == Verdict.Escalader), 15, 45);
        Assert.True(a.Select(c => c.Title).Distinct().Count() >= 6);
        // Every alert title exists in both a real and a benign version: the title never gives the answer.
        var all = Enumerable.Range(0, 400).Select(i => NightWatch.Generate(3, i)).ToArray();
        foreach (var title in all.Select(c => c.Title).Distinct())
            Assert.Equal(2, all.Where(c => c.Title == title).Select(c => c.Truth).Distinct().Count());

        var watch = new NightWatch(9);
        for (var i = 0; i < 5; i++) Assert.True(watch.Judge(watch.Current.Truth).Right);
        Assert.Equal(5, watch.Streak);
        Assert.True(watch.Score > 5 * NightWatch.BasePoints);
        for (var i = 0; i < 3; i++) Assert.False(watch.Judge(watch.Current.Truth == Verdict.Clore ? Verdict.Escalader : Verdict.Clore).Right);
        Assert.True(watch.Over);
        Assert.Equal(5, watch.BestStreak);
        Assert.False(watch.Judge(Verdict.Clore).Right);
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(77UL)]
    [InlineData(20261219UL)]
    public void HuntHypothesesAreProvableWithTheirDemonstration(ulong seed)
    {
        var hunt = Hunt.Open(seed);
        foreach (var o in hunt.Scenario.Objectives)
        {
            var demo = o.Hints[^1];
            var output = hunt.Execute(demo[(demo.IndexOf(':') + 1)..].Trim()).Output;
            Assert.Contains(o.Expected, output, StringComparison.OrdinalIgnoreCase);
            Assert.True(hunt.Submit(o.Id, o.Expected).IsSuccess);
        }
        Assert.True(hunt.Completed);
        Assert.Contains(Ghost.Core.Operations.NightShiftOperation.Signature, string.Join("\n", hunt.Scenario.Files.Select(f => f.Content)));
    }

    [Fact]
    public void ProfileKeepsBestScoresAndOldSavesLoad()
    {
        var profile = new OperatorProfile { NightWatchBest = 1240, HuntBest = 950 };
        var back = OperatorProfile.Deserialize(profile.Serialize());
        Assert.Equal(1240, back.NightWatchBest);
        Assert.Equal(950, back.HuntBest);
        var old = OperatorProfile.Deserialize(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "profile-v1.json")));
        Assert.Equal(0, old.HuntBest);
    }
}
