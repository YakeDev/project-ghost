using Ghost.Core.Operations;
using Ghost.Core.Station;
using Xunit;

namespace Ghost.Core.Tests;

public sealed class ProgressionTests
{
    private static MissionRun Open(ulong seed)
    {
        var run = new MissionRun(NightShiftMission.Instance, seed, GuidanceLevel.Expert);
        run.OpenAlert();
        run.AcceptContract();
        return run;
    }

    private static DetectionRule Rule(string text)
    {
        Assert.True(DetectionRule.TryParse(text, out var rule, out var error), error);
        return rule;
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(42UL)]
    [InlineData(20261219UL)]
    public void ATightRuleCatchesTheAttackerWithoutFalsePositives(ulong seed)
    {
        var scenario = NightShiftMission.Instance.Build(seed).Scenario;
        var (catches, falsePositives) = RuleEngine.Grade(Rule("title: Force brute SSH\nkeywords: Failed password\nthreshold: 20"), scenario);
        Assert.True(catches);
        Assert.Equal(0, falsePositives);
    }

    [Fact]
    public void ALooseRuleIsSavedButFlagsLegitimateSources()
    {
        var scenario = NightShiftMission.Instance.Build(5).Scenario;
        var profile = new OperatorProfile();
        var (saved, message) = RuleEngine.Save(profile, Rule("title: Tout\nkeywords: Accepted\nthreshold: 1"), scenario);
        Assert.True(saved);
        Assert.Single(profile.Rules);
        Assert.Contains("légitime", message);
        Assert.Equal(SkillLevel.Decouverte, profile.Skill(RuleEngine.RuleSkill.Id));

        RuleEngine.Save(profile, Rule("title: Tout\nkeywords: Failed password\nthreshold: 20"), scenario);
        Assert.Single(profile.Rules);
        Assert.Equal(SkillLevel.Pratiquee, profile.Skill(RuleEngine.RuleSkill.Id));
    }

    [Fact]
    public void RulesAreCappedAndSurviveAProfileRoundTrip()
    {
        var scenario = NightShiftMission.Instance.Build(5).Scenario;
        var profile = new OperatorProfile();
        for (var i = 0; i < 32; i++) Assert.True(RuleEngine.Save(profile, Rule($"title: R{i}\nkeywords: Failed\nthreshold: 3"), scenario).Saved);
        Assert.False(RuleEngine.Save(profile, Rule("title: R99\nkeywords: Failed\nthreshold: 3"), scenario).Saved);
        var back = OperatorProfile.Deserialize(profile.Serialize());
        Assert.Equal(32, back.Rules.Count);
        Assert.NotEmpty(RuleEngine.Run(back.Rules, scenario));
    }

    [Fact]
    public void TheNullSignatureHidesInTheRotatedLogAndCanBePinned()
    {
        var run = Open(9);
        Assert.Equal(NightShiftOperation.Signature, run.Blueprint.Anomaly);
        var rotated = run.Execute("cat /var/log/auth.log.1").Output;
        Assert.Contains(NightShiftOperation.Signature, rotated);
        Assert.DoesNotContain(NightShiftOperation.Signature, run.Execute("cat /var/log/auth.log").Output);

        Assert.False(run.PinAnomaly("Failed password for root"));
        Assert.False(run.PinAnomaly(new string('x', 151) + NightShiftOperation.Signature));
        var line = rotated.Split('\n').First(l => l.Contains(NightShiftOperation.Signature));
        Assert.True(run.PinAnomaly(line));
        Assert.True(run.AnomalyPinned);
        Assert.False(run.PinAnomaly(line));
    }

    [Fact]
    public void PinnedAnomalyGoesOnTheBoardEvenIfTheMissionFails()
    {
        var run = Open(9);
        Assert.True(run.PinAnomaly("0x4e554c4c"));
        Assert.True(MissionRun.TryRestore(run.Checkpoint(), out var restored));
        Assert.True(restored!.AnomalyPinned);
        run.SubmitReport(Array.Empty<string>(), Array.Empty<string>());
        var profile = new OperatorProfile();
        profile.Record(run.Blueprint, run.Outcome());
        Assert.Contains("OP-01", profile.Board);
        Assert.Single(NullBoard.Found(profile));
        Assert.Single(NullBoard.Deductions(profile));
    }

    [Fact]
    public void BoardDeductionsGrowWithTheCluesAndRevealNothingBeyondObservations()
    {
        var profile = new OperatorProfile();
        Assert.Empty(NullBoard.Deductions(profile));
        foreach (var clue in NullBoard.Clues) profile.Board.Add(clue.MissionId);
        Assert.Equal(5, NullBoard.Deductions(profile).Count());
        Assert.Equal(8, NullBoard.Clues.Select(c => c.MissionId).Distinct().Count());
    }

    [Fact]
    public void EquipmentUnlocksWithMissions()
    {
        var profile = new OperatorProfile();
        Assert.Equal(new[] { "siem" }, LabEquipment.All.Where(i => LabEquipment.Unlocked(i, profile)).Select(i => i.Id));
        var run = Open(3);
        foreach (var o in run.Blueprint.Scenario.Objectives) run.Answer(o.Id, o.Expected);
        var f = run.Blueprint.Scenario.Facts;
        run.Apply("block", f["attacker"]); run.Apply("block-relay", f["relay"]); run.Apply("disable", f["victim"]);
        run.SubmitReport(Array.Empty<string>(), Array.Empty<string>());
        profile.Record(run.Blueprint, run.Outcome());
        Assert.Equal(new[] { "siem", "rules", "board" }, LabEquipment.All.Where(i => LabEquipment.Unlocked(i, profile)).Select(i => i.Id));
    }
}
