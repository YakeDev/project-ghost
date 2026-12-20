using System.Security.Cryptography;
using System.Text;
using Ghost.Core.Station;
using Xunit;

namespace Ghost.Core.Tests;

/// <summary>
/// Non-regression for players' data: a profile saved by the first Station release must keep loading, with its
/// mission in progress, and OP-01 must keep generating the same world for the same seed (saves replay by seed).
/// </summary>
public sealed class CompatibilityTests
{
    private static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    [Fact]
    public void FirstStationProfileStillLoadsWithItsMissionInProgress()
    {
        var profile = OperatorProfile.Deserialize(Fixture("profile-v1.json"));
        Assert.True(profile.Onboarded);
        Assert.Equal(GuidanceLevel.Operateur, profile.Guidance);
        Assert.Equal(18, profile.Settings.FontSize);
        Assert.Equal(1520, profile.Missions["OP-01"].BestScore);
        Assert.Equal(SkillLevel.Pratiquee, profile.Skill("def.T1110.001"));
        Assert.True(MissionRun.TryRestore(profile.Active, out var run));
        Assert.Equal(MissionStage.Enquete, run!.Stage);
        Assert.Single(run.Evidence());
        Assert.Equal(1, run.Operation.Report().HintsUsed);
        Assert.Single(run.ActionJournal);
    }

    [Fact]
    public void NightShiftWorldIsStableForASeed()
    {
        var run = new MissionRun(NightShiftMission.Instance, 20261219, GuidanceLevel.Recrue);
        run.OpenAlert(); run.AcceptContract();
        var log = run.Operation.Execute("cat /var/log/auth.log").Output;
        Assert.Equal("F7BDC53BAC98D0A72FEBD4C906FC56580DEC1609E156E9A4A716C72CF348C68C",
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(log))));
    }

    [Fact]
    public void ReportDraftSurvivesAnInterruption()
    {
        var run = new MissionRun(NightShiftMission.Instance, 3, GuidanceLevel.Operateur);
        run.OpenAlert(); run.AcceptContract();
        foreach (var o in run.Blueprint.Scenario.Objectives) run.Answer(o.Id, o.Expected);
        var f = run.Blueprint.Scenario.Facts;
        run.Apply("block", f["attacker"]); run.Apply("block-relay", f["relay"]); run.Apply("disable", f["victim"]);
        run.SetReportChoice("mfa", true);
        run.SetReportChoice("reboot", true);
        run.SetReportChoice("reboot", false);
        run.SetReportChoice("T1078", true);
        Assert.True(MissionRun.TryRestore(run.Checkpoint(), out var resumed));
        Assert.Equal(MissionStage.Rapport, resumed!.Stage);
        Assert.True(resumed.IsChosen("mfa"));
        Assert.True(resumed.IsChosen("T1078"));
        Assert.False(resumed.IsChosen("reboot"));
    }
}
