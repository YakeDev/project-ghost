using Ghost.Core.Shell;
using Ghost.Core.Station;
using Xunit;

namespace Ghost.Core.Tests;

public sealed class StationTests
{
    private static MissionRun Open(ulong seed, GuidanceLevel level = GuidanceLevel.Operateur)
    {
        var run = new MissionRun(NightShiftMission.Instance, seed, level);
        run.OpenAlert();
        run.AcceptContract();
        return run;
    }

    private static void Investigate(MissionRun run)
    {
        foreach (var o in run.Blueprint.Scenario.Objectives)
            Assert.True(run.Answer(o.Id, o.Expected).IsSuccess);
    }

    private static void Contain(MissionRun run)
    {
        var f = run.Blueprint.Scenario.Facts;
        Assert.True(run.Apply("block", f["attacker"]).IsSuccess);
        Assert.True(run.Apply("block-relay", f["relay"]).IsSuccess);
        Assert.True(run.Apply("disable", f["victim"]).IsSuccess);
    }

    [Fact]
    public void FullMissionGoesFromAlertToDebrief()
    {
        var run = new MissionRun(NightShiftMission.Instance, 42, GuidanceLevel.Operateur);
        Assert.Equal(MissionStage.Alerte, run.Stage);
        Assert.False(run.Execute("ls").IsSuccess);
        run.OpenAlert();
        Assert.Equal(MissionStage.Contrat, run.Stage);
        run.AcceptContract();
        Assert.Equal(MissionStage.Enquete, run.Stage);
        Investigate(run);
        Assert.Equal(MissionStage.Action, run.Stage);
        Contain(run);
        Assert.Equal(MissionStage.Rapport, run.Stage);
        run.SubmitReport(run.Blueprint.Recommendations.Where(c => c.Correct).Select(c => c.Id),
            run.Blueprint.Techniques.Where(c => c.Correct).Select(c => c.Id));
        Assert.Equal(MissionStage.Debrief, run.Stage);
        var outcome = run.Outcome();
        Assert.Equal(outcome.Max - (run.Blueprint.Anomaly is null ? 0 : MissionRun.AnomalyBonus), outcome.Total);
        Assert.Equal("S", outcome.Grade);
        Assert.Empty(outcome.Damage.Skip(1));
    }

    [Fact]
    public void EvidenceCardsCarryTheProvingLine()
    {
        var run = Open(7);
        var attacker = run.Blueprint.Scenario.Facts["attacker"];
        run.Answer("1", attacker);
        var card = Assert.Single(run.Evidence());
        Assert.Contains(attacker, card.Proof);
        Assert.Contains("Failed password", card.Proof);
        Assert.Contains(card.Proof, run.Execute("cat /var/log/auth.log").Output);
    }

    [Fact]
    public void WrongTargetsAreRefusedWithAReasonAndCost()
    {
        var run = Open(9);
        Investigate(run);
        var office = run.Blueprint.Scenario.Facts["office"].Split(' ')[0];
        var refused = run.Apply("block", office);
        Assert.False(refused.IsSuccess);
        Assert.Contains("bureau", refused.Output);
        Assert.Contains("root", run.Apply("disable", "root").Output);
        Contain(run);
        run.SubmitReport(Array.Empty<string>(), Array.Empty<string>());
        var containment = run.Outcome().Score.Single(l => l.Label == "Confinement");
        Assert.Equal(3 * MissionRun.ActionPoints - 2 * MissionRun.WrongActionPenalty, containment.Points);
    }

    [Fact]
    public void ActionsWorkFromTheTerminalToo()
    {
        var run = Open(10);
        Investigate(run);
        var f = run.Blueprint.Scenario.Facts;
        var blocked = run.Execute($"block {f["attacker"]}");
        Assert.True(blocked.IsSuccess);
        Assert.Contains("autre adresse", blocked.Output);
        Assert.Contains(f["relay"], run.LiveLine(2));
        Assert.True(run.Execute($"block {f["relay"]}").IsSuccess);
        Assert.True(run.Execute($"disable {f["victim"].ToUpperInvariant()}").IsSuccess);
        Assert.Equal(MissionStage.Rapport, run.Stage);
        Assert.Contains("DROP", run.LiveLine(1) + run.LiveLine(2));
    }

    [Fact]
    public void AdversaryReactsToTheBlockByComingBackFromAnotherAddress()
    {
        var run = Open(13);
        Investigate(run);
        var f = run.Blueprint.Scenario.Facts;
        Assert.DoesNotContain(run.VisibleActions(), a => a.Id == "block-relay");
        Assert.False(run.Apply("block-relay", f["relay"]).IsSuccess);
        run.Apply("block", f["attacker"]);
        Assert.Contains(run.VisibleActions(), a => a.Id == "block-relay");
        run.Apply("disable", f["victim"]);
        Assert.Equal(MissionStage.Action, run.Stage);
        run.Apply("block-relay", f["relay"]);
        Assert.Equal(MissionStage.Rapport, run.Stage);
    }

    [Fact]
    public void TrapRecommendationsCostPointsAndAreExplained()
    {
        var run = Open(11);
        Investigate(run);
        Contain(run);
        run.SubmitReport(new[] { "keys", "reboot", "deletelog" }, new[] { "T1110.001", "T1566" });
        var outcome = run.Outcome();
        Assert.Equal(0, outcome.Score.Single(l => l.Label == "Rapport").Points);
        Assert.Contains(outcome.Recommendations, f => f.Choice.Id == "reboot" && !f.Right);
        Assert.Contains(outcome.Techniques, f => f.Choice.Id == "T1566" && !f.Right);
    }

    [Fact]
    public void RecrueTutorialAdvancesOnTheRightCommandAndCanBeSkipped()
    {
        var run = Open(3, GuidanceLevel.Recrue);
        Assert.True(run.TutorialActive);
        Assert.Equal(0, run.TutorialIndex);
        run.Execute("ls");
        Assert.Equal(0, run.TutorialIndex);
        run.Execute("cat brief.txt");
        Assert.Equal(1, run.TutorialIndex);
        run.SkipTutorialStep();
        Assert.Equal(2, run.TutorialIndex);
        run.Execute("grep Failed /var/log/auth.log | wc -l");
        Assert.Equal(5, run.TutorialIndex);
        Assert.False(Open(3, GuidanceLevel.Operateur).TutorialActive);
    }

    [Fact]
    public void EveryTutorialExampleIsAValidCommand()
    {
        var run = Open(5, GuidanceLevel.Recrue);
        var attacker = run.Blueprint.Scenario.Facts["attacker"];
        foreach (var step in run.Blueprint.Tutorial)
        {
            var command = step.Example.Replace("<adresse>", attacker);
            Assert.True(run.Execute(command).IsSuccess, command);
        }
        Assert.False(run.TutorialActive);
    }

    [Fact]
    public void IncidentClockAdvancesOnlyDuringTheOperationAndStopsWhenContained()
    {
        var run = new MissionRun(NightShiftMission.Instance, 4, GuidanceLevel.Operateur);
        run.Tick(5);
        Assert.Equal(0, run.ElapsedSeconds);
        run.OpenAlert(); run.AcceptContract();
        for (var i = 0; i < 100; i++) run.Tick(5);
        Assert.Equal(500, run.ElapsedSeconds);
        Assert.Equal("discovery", run.CurrentPhase!.Id);
        run.Tick(5, paused: true);
        Assert.Equal(500, run.ElapsedSeconds);
        Investigate(run); Contain(run);
        run.Tick(5);
        Assert.Equal(500, run.ElapsedSeconds);
        run.SubmitReport(Array.Empty<string>(), Array.Empty<string>());
        var outcome = run.Outcome();
        Assert.Equal(2, outcome.Damage.Count);
        Assert.Equal(2, outcome.Prevented.Count);
    }

    [Fact]
    public void CheckpointRestoresEveryStage()
    {
        var run = Open(21, GuidanceLevel.Recrue);
        run.Execute("cat brief.txt");
        run.Answer("1", "203.0.113.1");
        run.Hint("2");
        run.Tick(5);
        AssertRoundTrip(run);
        Investigate(run);
        run.Apply("block", "10.20.0.1");
        AssertRoundTrip(run);
        Contain(run);
        AssertRoundTrip(run);
        run.SubmitReport(new[] { "keys", "port" }, new[] { "T1078" });
        AssertRoundTrip(run);
    }

    private static void AssertRoundTrip(MissionRun run)
    {
        Assert.True(MissionRun.TryRestore(run.Checkpoint(), out var restored));
        Assert.Equal(run.Stage, restored!.Stage);
        Assert.Equal(run.TutorialIndex, restored.TutorialIndex);
        Assert.Equal(run.Evidence(), restored.Evidence());
        Assert.Equal(run.ElapsedSeconds, restored.ElapsedSeconds);
        if (run.Finished) Assert.Equal(run.Outcome().Total, restored.Outcome().Total);
    }

    [Fact]
    public void TamperedMissionCheckpointIsRejected()
    {
        var good = Open(1).Checkpoint();
        Assert.False(MissionRun.TryRestore(good with { MissionId = "OP-99" }, out _));
        Assert.False(MissionRun.TryRestore(good with { Stage = MissionStage.Rapport }, out _));
        Assert.False(MissionRun.TryRestore(good with { Actions = new[] { new ActionRecord("block", "1.2.3.4", true) } }, out _));
        Assert.False(MissionRun.TryRestore(good with { ElapsedSeconds = -1 }, out _));
    }

    [Fact]
    public void ProfileProgressesSkillsByLevelAndMastersAfterTwoExpertSeeds()
    {
        var profile = new OperatorProfile();
        MissionOutcome Play(ulong seed, GuidanceLevel level)
        {
            var run = Open(seed, level);
            Investigate(run); Contain(run);
            run.SubmitReport(Array.Empty<string>(), Array.Empty<string>());
            return run.Outcome();
        }
        var bp = NightShiftMission.Instance.Build(1);
        profile.Record(bp, Play(1, GuidanceLevel.Recrue));
        Assert.Equal(SkillLevel.Decouverte, profile.Skill("def.T1110.001"));
        profile.Record(bp, Play(2, GuidanceLevel.Operateur));
        Assert.Equal(SkillLevel.Pratiquee, profile.Skill("def.T1110.001"));
        profile.Record(bp, Play(3, GuidanceLevel.Expert));
        profile.Record(bp, Play(3, GuidanceLevel.Expert));
        Assert.Equal(SkillLevel.Pratiquee, profile.Skill("def.T1110.001"));
        profile.Record(bp, Play(4, GuidanceLevel.Expert));
        Assert.Equal(SkillLevel.Maitrisee, profile.Skill("def.T1110.001"));
        Assert.Equal(5, profile.Missions["OP-01"].Runs);
        Assert.True(profile.Completed("OP-01"));
    }

    [Fact]
    public void ProfileRoundTripsAndSurvivesGarbage()
    {
        var profile = new OperatorProfile { Onboarded = true, Guidance = GuidanceLevel.Expert };
        profile.Settings.Volume = 0.3;
        var run = Open(8);
        run.Answer("1", run.Blueprint.Scenario.Facts["attacker"]);
        profile.Active = run.Checkpoint();
        var copy = OperatorProfile.Deserialize(profile.Serialize());
        Assert.True(copy.Onboarded);
        Assert.Equal(GuidanceLevel.Expert, copy.Guidance);
        Assert.Equal(0.3, copy.Settings.Volume);
        Assert.True(MissionRun.TryRestore(copy.Active, out var restored));
        Assert.Single(restored!.Evidence());

        Assert.False(OperatorProfile.Deserialize("{not json").Onboarded);
        Assert.False(OperatorProfile.Deserialize("{\"Version\":99,\"Onboarded\":true}").Onboarded);
        Assert.Equal(1.0, OperatorProfile.Deserialize("{\"Version\":1,\"Settings\":{\"Volume\":7}}").Settings.Volume);
        Assert.Null(OperatorProfile.Deserialize("{\"Version\":1,\"Active\":{\"MissionId\":\"OP-01\",\"Seed\":1,\"Guidance\":\"Recrue\",\"Stage\":\"Debrief\",\"Journal\":[],\"TutorialIndex\":0,\"Actions\":[],\"Recommendations\":[],\"Techniques\":[],\"ElapsedSeconds\":0}}").Active);
    }

    [Theory]
    [InlineData("gr", "grep ")]
    [InlineData("cat bri", "cat brief.txt ")]
    [InlineData("head /var/l", "head /var/log/")]
    [InlineData("cat /var/log/a", "cat /var/log/auth.log ")]
    [InlineData("grep x /var/log/auth.log | so", "grep x /var/log/auth.log | sort ")]
    public void TabCompletesCommandsAndPaths(string input, string expected)
    {
        var run = Open(1);
        var completion = ShellCompletion.Complete(input, run.Operation.CommandNames, run.Operation.VisiblePaths(), run.Operation.WorkingDirectory);
        Assert.Equal(expected, completion.Text);
    }

    [Fact]
    public void TabListsCandidatesWhenAmbiguous()
    {
        var run = Open(1);
        var completion = ShellCompletion.Complete("cat ", run.Operation.CommandNames, run.Operation.VisiblePaths(), run.Operation.WorkingDirectory);
        Assert.Contains("brief.txt", completion.Candidates);
        Assert.Contains("notes.txt", completion.Candidates);
    }

    [Fact]
    public void DetectionRuleFindsTheBruteForceSource()
    {
        Assert.True(DetectionRule.TryParse("title: Force brute SSH\nkeywords: Failed password\nexclude: 10.20.0.\nthreshold: 20", out var rule, out var error), error);
        var run = Open(12);
        var hits = rule.Evaluate(run.Execute("cat /var/log/auth.log").Output);
        var hit = Assert.Single(hits);
        Assert.Equal(run.Blueprint.Scenario.Facts["attacker"], hit.Source);
        Assert.False(DetectionRule.TryParse("title: x\nkeywords: a", out _, out _));
        Assert.False(DetectionRule.TryParse("nimporte quoi", out _, out _));
    }

    [Fact]
    public void ReconstructionShowsRealTracesInOrder()
    {
        var run = Open(17);
        var log = run.Execute("cat /var/log/auth.log").Output;
        var steps = run.Blueprint.Reconstruction;
        Assert.True(steps.Count >= 5);
        foreach (var step in steps.Where(s => s.Actor != TimelineActor.Defense))
        {
            Assert.NotEmpty(step.Traces);
            Assert.All(step.Traces, t => Assert.Contains(t, log));
        }
        Assert.Contains(steps, s => s.Technique.StartsWith("T1110.001"));
        Assert.Contains(steps, s => s.Technique.StartsWith("T1078"));
        Assert.Contains(run.Blueprint.Scenario.Facts["relay"], string.Join("\n", steps[^1].Traces));
    }

    [Fact]
    public void ProfileRemembersTheLastSeedForTheMiroir()
    {
        var profile = new OperatorProfile();
        var run = Open(77);
        Investigate(run); Contain(run);
        run.SubmitReport(Array.Empty<string>(), Array.Empty<string>());
        profile.Record(run.Blueprint, run.Outcome());
        Assert.Equal(77UL, profile.Missions["OP-01"].LastSeed);
        Assert.Equal(0UL, OperatorProfile.Deserialize(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "profile-v1.json"))).Missions["OP-01"].LastSeed);
    }

    [Fact]
    public void GameTextIsFrench()
    {
        var run = Open(2);
        Assert.Contains("commande inconnue", run.Execute("nmap").Output);
        Assert.Contains("Seul | est disponible", run.Execute("ls; ls").Output);
        Assert.Contains("prouvés", run.Execute("report").Output);
        Assert.All(run.Blueprint.Scenario.Objectives, o => Assert.EndsWith(" ?", o.Prompt));
    }
}
