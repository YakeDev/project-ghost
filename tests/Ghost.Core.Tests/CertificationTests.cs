using Ghost.Core.Station;
using Xunit;

namespace Ghost.Core.Tests;

public sealed class CertificationTests
{
    private static readonly DateTime Day = new(2026, 12, 20);

    private static OperatorProfile Veteran()
    {
        var profile = new OperatorProfile { NightWatchBest = 1400, HuntBest = 600 };
        foreach (var d in MissionCatalog.All)
        {
            profile.Missions[d.Id] = new MissionRecord { Runs = 1, Completions = 1, BestScore = 1500, BestGrade = "S" };
            profile.Board.Add(d.Id);
        }
        foreach (var dilemma in Dilemmas.All) profile.Choices[dilemma.Id] = dilemma.Options[0].Id;
        Assert.True(DetectionRule.TryParse("title: Force brute SSH\nkeywords: Failed password\nthreshold: 20", out var rule, out _));
        profile.Rules.Add(rule!);
        foreach (var id in new[] { "def.T1110.001", "def.T1078", "base.logs" })
            profile.Skills[id] = new SkillRecord { Level = SkillLevel.Maitrisee, ExpertSeeds = new() { 1, 2 } };
        return profile;
    }

    [Fact]
    public void ANewOperatorHasNothingAndSeesWhatIsMissing()
    {
        var profile = new OperatorProfile();
        Assert.Empty(Certifications.Award(profile, Day));
        Assert.All(Certifications.All, c => Assert.Equal(0, c.MetCount(profile)));
        Assert.All(Certifications.All, c => Assert.NotEmpty(c.Requirements));
        Assert.Equal(Certifications.All.Count, Certifications.All.Select(c => c.Id).Distinct().Count());
    }

    [Fact]
    public void AVeteranEarnsAllFiveInOnePassAndKeepsThem()
    {
        var profile = Veteran();
        var earned = Certifications.Award(profile, Day);
        Assert.Equal(Certifications.All.Select(c => c.Id), earned.Select(c => c.Id).OrderBy(id => Certifications.All.ToList().FindIndex(c => c.Id == id)));
        Assert.All(profile.Certificates.Values, date => Assert.Equal("2026-12-20", date));
        Assert.Empty(Certifications.Award(profile, Day.AddDays(1)));

        // Earned is earned: losing a condition later does not take a certification back.
        profile.Rules.Clear();
        Assert.Empty(Certifications.Award(profile, Day.AddDays(2)));
        Assert.True(Certifications.Has(profile, "cert.investigation"));
    }

    [Fact]
    public void EachRequirementIsChecked()
    {
        var profile = Veteran();
        profile.NightWatchBest = Certifications.WatchThreshold - 1;
        profile.Missions["OP-08"].BestGrade = "B";
        profile.HuntBest = 0;
        var earned = Certifications.Award(profile, Day).Select(c => c.Id).ToArray();
        Assert.Equal(new[] { "cert.investigation", "cert.response" }, earned);
        var triage = Certifications.All.Single(c => c.Id == "cert.triage");
        Assert.Equal(triage.Requirements.Count - 1, triage.MetCount(profile));
    }

    [Fact]
    public void TheCardSummarisesTheOperatorAndTheSaveRoundTrips()
    {
        var profile = Veteran();
        profile.Callsign = OperatorCard.CleanCallsign("  ké-ra_42 <script>  ");
        Assert.Equal("KÉ-RA_42SCRIPT", profile.Callsign);
        Certifications.Award(profile, Day);
        var card = OperatorCard.Build(profile);
        Assert.Equal(MissionCatalog.All.Count, card.Missions);
        Assert.Equal(3, card.Mastered);
        Assert.Equal(5, card.Certificates.Count);
        Assert.Matches("^GH-[0-9A-F]{4}-[0-9A-F]{4}$", card.Matricule);
        Assert.Equal(card.Matricule, OperatorCard.Badge(profile.Callsign));
        Assert.NotEqual(card.Matricule, OperatorCard.Badge("AUTRE"));
        var text = card.ToText();
        Assert.Contains("GHOST-O5 Opérateur confirmé · 2026-12-20", text);
        Assert.Contains("sans valeur officielle", text);

        var back = OperatorProfile.Deserialize(profile.Serialize());
        Assert.Equal(profile.Callsign, back.Callsign);
        Assert.Equal(5, back.Certificates.Count);
        Assert.Equal(OperatorCard.DefaultCallsign, OperatorCard.Build(new OperatorProfile()).Callsign);
    }

    [Fact]
    public void OldSavesLoadAndBadValuesAreCleaned()
    {
        var old = OperatorProfile.Deserialize(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "profile-v1.json")));
        Assert.Empty(old.Certificates);
        Assert.Equal("", old.Callsign);
        var json = new OperatorProfile { Callsign = new string('x', 300), Certificates = { ["cert.triage"] = new string('9', 400) } }.Serialize();
        var cleaned = OperatorProfile.Deserialize(json);
        Assert.Equal(OperatorCard.MaxCallsign, cleaned.Callsign.Length);
        Assert.Empty(cleaned.Certificates);
    }
}
