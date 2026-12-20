using Ghost.Core.Station;
using Xunit;

namespace Ghost.Core.Tests;

public sealed class DilemmaTests
{
    private static MissionRun ToReport(string id, ulong seed = 5)
    {
        Assert.True(MissionCatalog.TryGet(id, out var definition));
        var run = new MissionRun(definition!, seed, GuidanceLevel.Operateur);
        run.OpenAlert(); run.AcceptContract();
        foreach (var o in run.Blueprint.Scenario.Objectives) run.Answer(o.Id, o.Expected);
        foreach (var a in run.Blueprint.Actions.OrderBy(a => a.RevealedBy is null ? 0 : 1)) run.Apply(a.Id, a.Expected);
        Assert.Equal(MissionStage.Rapport, run.Stage);
        return run;
    }

    [Fact]
    public void EveryMissionHasOneDilemmaWithDistinctOptions()
    {
        foreach (var definition in MissionCatalog.All)
        {
            var dilemma = Dilemmas.For(definition.Id);
            Assert.NotNull(dilemma);
            Assert.InRange(dilemma!.Options.Count, 2, 4);
            Assert.Equal(dilemma.Options.Count, dilemma.Options.Select(o => o.Id).Distinct().Count());
            Assert.All(dilemma.Options, o => Assert.True(o.Id.Length <= 32 && o.Later.Length > 0 && o.Consequence.Length > 0));
        }
        Assert.Equal(Dilemmas.All.Count, Dilemmas.All.Select(d => d.Id).Distinct().Count());
        Assert.All(Dilemmas.All.SelectMany(d => d.Options).Select(o => o.Echo).OfType<DilemmaEcho>(),
            e => Assert.True(MissionCatalog.TryGet(e.MissionId, out _)));
    }

    [Fact]
    public void ADecisionIsTakenAtTheReportKeptInTheSaveAndNeverScored()
    {
        var run = ToReport("OP-02");
        var before = run.Outcome().Total;
        Assert.False(run.Decide("nimporte"));
        Assert.True(run.Decide("names"));
        Assert.Equal(before, run.Outcome().Total);
        Assert.True(MissionRun.TryRestore(run.Checkpoint(), out var resumed));
        Assert.Equal("names", resumed!.Decision);
        run.SubmitReport(Array.Empty<string>(), Array.Empty<string>());
        Assert.False(run.Decide("aggregate"));
        Assert.True(MissionRun.TryRestore(run.Checkpoint(), out var done));
        Assert.Equal("names", done!.Decision);
        Assert.Equal(MissionStage.Debrief, done.Stage);
    }

    [Fact]
    public void TamperedDecisionIsRejected()
    {
        var run = ToReport("OP-03");
        run.Decide("now");
        Assert.False(MissionRun.TryRestore(run.Checkpoint() with { Decision = "pirater" }, out _));
    }

    [Fact]
    public void DecisionsShapeReputationNewsAndLaterMissions()
    {
        var profile = new OperatorProfile();
        var run = ToReport("OP-02");
        run.Decide("names");
        run.SubmitReport(Array.Empty<string>(), Array.Empty<string>());
        profile.Record(run.Blueprint, run.Outcome());
        Assert.Equal("names", profile.Choices["d.op02.names"]);
        var reputation = Dilemmas.Reputation(profile);
        Assert.True(reputation[Faction.Public] < 0);
        Assert.Contains(Dilemmas.News(profile), n => n.Text.Contains("signalement", StringComparison.OrdinalIgnoreCase));
        Assert.Single(Dilemmas.Echoes(profile, "OP-06"));
        Assert.Empty(Dilemmas.Echoes(profile, "OP-05"));

        // A replay with another decision replaces the first one: reputation is recomputed, not stacked.
        var again = ToReport("OP-02", 6);
        again.Decide("aggregate");
        again.SubmitReport(Array.Empty<string>(), Array.Empty<string>());
        profile.Record(again.Blueprint, again.Outcome());
        Assert.True(Dilemmas.Reputation(profile)[Faction.Public] > 0);
        Assert.Empty(Dilemmas.Echoes(profile, "OP-06"));

        var back = OperatorProfile.Deserialize(profile.Serialize());
        Assert.Equal(Dilemmas.Reputation(profile), Dilemmas.Reputation(back));
    }

    [Fact]
    public void OldSavesWithoutDecisionsStillLoad()
    {
        var profile = OperatorProfile.Deserialize(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "profile-v1.json")));
        Assert.NotNull(profile.Active);
        Assert.Empty(profile.Choices);
        Assert.All(Dilemmas.Reputation(profile).Values, v => Assert.Equal(0, v));
    }
}
