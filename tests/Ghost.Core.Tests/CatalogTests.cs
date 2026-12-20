using System.Text.RegularExpressions;
using Ghost.Core.Shell;
using Ghost.Core.Station;
using Xunit;

namespace Ghost.Core.Tests;

/// <summary>Checks every mission of the catalog the same way, so a new mission cannot ship half-built.</summary>
public sealed class CatalogTests
{
    public static TheoryData<string, ulong> Missions()
    {
        var data = new TheoryData<string, ulong>();
        foreach (var definition in MissionCatalog.All)
            foreach (var seed in new ulong[] { 1, 7, 20261219, 987654321 })
                data.Add(definition.Id, seed);
        return data;
    }

    private static MissionRun Open(string id, ulong seed, GuidanceLevel level = GuidanceLevel.Operateur)
    {
        Assert.True(MissionCatalog.TryGet(id, out var definition));
        var run = new MissionRun(definition!, seed, level);
        run.OpenAlert();
        run.AcceptContract();
        return run;
    }

    private static readonly Regex Placeholder = new("<[a-zé-]+>");

    /// <summary>Every way to fill the command's placeholders with answers of the mission.</summary>
    private static IEnumerable<string> Fill(string command, MissionRun run)
    {
        var answers = run.Blueprint.Scenario.Objectives.Select(o => o.Expected).Concat(run.Blueprint.Scenario.Facts.Values).Distinct().ToArray();
        IEnumerable<string> results = new[] { command };
        foreach (Match _ in Placeholder.Matches(command))
            results = results.SelectMany(c => answers.Select(a => Placeholder.Replace(c, a, 1)));
        return results.Take(400);
    }

    [Theory]
    [MemberData(nameof(Missions))]
    public void MissionPlaysFromAlertToDebriefWithTheReaction(string id, ulong seed)
    {
        var run = Open(id, seed);
        foreach (var o in run.Blueprint.Scenario.Objectives)
            Assert.True(run.Answer(o.Id, o.Expected).IsSuccess, $"{id} objective {o.Id}");
        Assert.Equal(MissionStage.Action, run.Stage);
        foreach (var action in run.Blueprint.Actions.Where(a => a.RevealedBy is null))
            Assert.True(run.Apply(action.Id, action.Expected).IsSuccess, $"{id} action {action.Id}");
        foreach (var action in run.Blueprint.Actions.Where(a => a.RevealedBy is not null))
            Assert.True(run.Apply(action.Id, action.Expected).IsSuccess, $"{id} reaction {action.Id}");
        Assert.Equal(MissionStage.Rapport, run.Stage);
        run.SubmitReport(run.Blueprint.Recommendations.Where(c => c.Correct).Select(c => c.Id), run.Blueprint.Techniques.Where(c => c.Correct).Select(c => c.Id));
        Assert.Equal(MissionStage.Debrief, run.Stage);
        Assert.Equal("S", run.Outcome().Grade);
        Assert.True(MissionRun.TryRestore(run.Checkpoint(), out var restored));
        Assert.Equal(MissionStage.Debrief, restored!.Stage);
    }

    [Theory]
    [MemberData(nameof(Missions))]
    public void EveryDemonstrationHintLeadsToTheAnswer(string id, ulong seed)
    {
        var run = Open(id, seed);
        foreach (var o in run.Blueprint.Scenario.Objectives)
        {
            var demo = o.Hints[^1];
            var command = demo[(demo.IndexOf(':') + 1)..].Trim();
            Assert.True(Fill(command, run).Any(c => run.Execute(c) is { IsSuccess: true } r && r.Output.Contains(o.Expected, StringComparison.OrdinalIgnoreCase)),
                $"{id} seed {seed} objective {o.Id}: « {command} » never shows {o.Expected}");
        }
    }

    [Theory]
    [MemberData(nameof(Missions))]
    public void EveryTutorialExampleRunsAndAdvances(string id, ulong seed)
    {
        var run = Open(id, seed, GuidanceLevel.Recrue);
        foreach (var step in run.Blueprint.Tutorial)
        {
            Assert.True(step.Matches(step.Example), $"{id}: the example does not match its own tokens: {step.Example}");
            Assert.True(Fill(step.Example, run).Any(c => run.Execute(c) is { IsSuccess: true } r && r.Output.Length > 0), $"{id}: {step.Example}");
        }
        Assert.False(run.TutorialActive);
    }

    [Theory]
    [MemberData(nameof(Missions))]
    public void WrongTargetsAreRefusedAndExpectedTargetsAreNotListedAsWrong(string id, ulong seed)
    {
        var run = Open(id, seed);
        foreach (var o in run.Blueprint.Scenario.Objectives) run.Answer(o.Id, o.Expected);
        foreach (var action in run.Blueprint.Actions)
        {
            Assert.DoesNotContain(action.Expected, action.KnownWrong.Keys);
            if (action.RevealedBy is not null) continue;
            var wrong = action.KnownWrong.Keys.FirstOrDefault();
            if (wrong is not null) Assert.False(run.Apply(action.Id, wrong).IsSuccess, $"{id} {action.Id} accepted {wrong}");
        }
    }

    [Theory]
    [MemberData(nameof(Missions))]
    public void TheReconstructionUsesRealTracesAndTheSignatureIsHidden(string id, ulong seed)
    {
        var run = Open(id, seed);
        var blueprint = run.Blueprint;
        var everything = string.Join("\n", blueprint.Scenario.Files.Select(f => f.Content));
        Assert.True(blueprint.Reconstruction.Count >= 5);
        foreach (var step in blueprint.Reconstruction.Where(s => s.Actor != TimelineActor.Defense))
            Assert.All(step.Traces, t => Assert.Contains(t, everything));
        Assert.Equal(NightShiftOperationSignature, blueprint.Anomaly);
        Assert.Contains(NightShiftOperationSignature, everything);
        Assert.DoesNotContain(blueprint.Scenario.Objectives, o => o.Prompt.Contains("0x", StringComparison.Ordinal));
        Assert.Contains(NullBoard.Clues, c => c.MissionId == id);
        Assert.True(run.PinAnomaly(NightShiftOperationSignature));
        Assert.NotNull(blueprint.Chart);
        Assert.Contains(blueprint.Scenario.Files, f => f.Path == blueprint.Chart!.File);
    }

    [Theory]
    [MemberData(nameof(Missions))]
    public void GenerationIsDeterministicAndUsesDocumentationAddresses(string id, ulong seed)
    {
        Assert.True(MissionCatalog.TryGet(id, out var definition));
        var a = definition!.Build(seed).Scenario.Files.Select(f => f.Content).ToArray();
        var b = definition.Build(seed).Scenario.Files.Select(f => f.Content).ToArray();
        Assert.Equal(a, b);
        foreach (Match ip in Regex.Matches(string.Join("\n", a), @"\b(\d{1,3})\.(\d{1,3})\.(\d{1,3})\.(\d{1,3})\b"))
        {
            var text = ip.Value;
            Assert.True(text.StartsWith("10.") || text.StartsWith("192.0.2.") || text.StartsWith("198.51.100.") || text.StartsWith("203.0.113.") || text.StartsWith("127."),
                $"{id}: {text} is not a private or documentation address");
        }
    }

    [Fact]
    public void TheWholeChapterMakesAnOperatorAndFillsTheBoard()
    {
        var profile = new OperatorProfile();
        Assert.Equal("Recrue", profile.Grade);
        foreach (var definition in MissionCatalog.All)
        {
            Assert.True(definition.Requires.All(profile.Completed), $"{definition.Id} is locked");
            var run = Open(definition.Id, 42);
            Assert.True(run.PinAnomaly(Ghost.Core.Operations.NightShiftOperation.Signature));
            foreach (var o in run.Blueprint.Scenario.Objectives) run.Answer(o.Id, o.Expected);
            foreach (var a in run.Blueprint.Actions.OrderBy(a => a.RevealedBy is null ? 0 : 1)) run.Apply(a.Id, a.Expected);
            run.SubmitReport(run.Blueprint.Recommendations.Where(c => c.Correct).Select(c => c.Id), run.Blueprint.Techniques.Where(c => c.Correct).Select(c => c.Id));
            profile.Record(run.Blueprint, run.Outcome());
        }
        Assert.Equal(8, MissionCatalog.All.Count);
        Assert.Equal("Opérateur", profile.Grade);
        Assert.Equal(8, NullBoard.Found(profile).Count);
        Assert.Equal(5, NullBoard.Deductions(profile).Count());
        Assert.All(LabEquipment.All, item => Assert.True(LabEquipment.Unlocked(item, profile)));
        var back = OperatorProfile.Deserialize(profile.Serialize());
        Assert.Equal("Opérateur", back.Grade);
    }

    [Fact]
    public void CampaignOrderIsAChain()
    {
        var ids = MissionCatalog.All.Select(d => d.Id).ToArray();
        Assert.Equal(ids.Distinct().Count(), ids.Length);
        for (var i = 1; i < ids.Length; i++)
            Assert.Contains(ids[i - 1], MissionCatalog.All[i].Requires);
    }

    private const string NightShiftOperationSignature = Ghost.Core.Operations.NightShiftOperation.Signature;
}
