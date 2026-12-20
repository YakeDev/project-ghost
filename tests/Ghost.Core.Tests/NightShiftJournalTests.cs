using Ghost.Core.Operations;
using Ghost.Core.Station;
using Xunit;

namespace Ghost.Core.Tests;

public sealed class NightShiftJournalTests
{
    [Theory]
    [InlineData(7)]
    [InlineData(20261219)]
    [InlineData(42)]
    [InlineData(983)]
    public void ProjectionPreservesAllLoginsInOrderAndMatchesTheMission(int seed)
    {
        var scenario = NightShiftOperation.Generate((ulong)seed);
        var rows = NightShiftJournal.Read(scenario);
        var log = scenario.Files.Single(f => f.Path == "/var/log/auth.log").Content;
        var original = log.Split('\n').Where(l => l.Contains("Accepted ") || l.Contains("Failed "));
        Assert.Equal(original, rows.Select(r => r.Original));
        var fromSource = rows.Where(r => r.Source == scenario.Facts["attacker"]).ToArray();
        var success = Assert.Single(fromSource, r => r.Success);
        Assert.Equal(scenario.Facts["victim"], success.Account);
        Assert.Equal(scenario.Facts["breach"], success.Time);
        Assert.Equal(scenario.Facts["failures"], fromSource.Count(r => !r.Success).ToString(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Contains(rows, r => r.Success && r.Original.Contains("Accepted publickey"));
        Assert.Contains(rows, r => !r.Success && r.Original.Contains("invalid user"));
    }

    [Fact]
    public void ViewingTheLogDoesNotSubmitAnswersOrMoveTime()
    {
        var run = new MissionRun(NightShiftMission.Instance, 42, GuidanceLevel.Recrue);
        run.OpenAlert();
        run.AcceptContract();
        var before = run.Checkpoint();
        Assert.NotEmpty(NightShiftJournal.Read(run.Blueprint.Scenario));
        Assert.Empty(run.Evidence());
        Assert.Equal(before.TutorialIndex, run.TutorialIndex);
        Assert.Equal(before.ElapsedSeconds, run.ElapsedSeconds);
        Assert.Equal(MissionStage.Enquete, run.Stage);
    }
}
