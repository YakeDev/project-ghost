using Ghost.Core.Station;
using Xunit;

namespace Ghost.Core.Tests;

public class IntranetTests
{
    [Fact]
    public void TheAttackReferenceGrowsWithFinishedMissions()
    {
        var profile = new OperatorProfile { Callsign = "KERA-7" };
        Assert.Empty(Intranet.Open("intranet://ghost/attack", profile).Links);
        profile.Missions["OP-01"] = new MissionRecord { Runs = 1, Completions = 1 };
        var index = Intranet.Open("intranet://ghost/attack", profile);
        var link = Assert.Single(index.Links, l => l.Label.StartsWith("T1110.001", StringComparison.Ordinal));
        var page = Intranet.Open(link.Address, profile);
        Assert.Equal("T1110.001", page.Title);
        Assert.Contains(page.Paragraphs, p => p.Contains("OP-01"));
        Assert.Equal("Page introuvable", Intranet.Open("intranet://ghost/attack/T1486", profile).Title);
    }

    [Fact]
    public void EveryMenuPageOpensAndUnknownAddressesStayInside()
    {
        var profile = new OperatorProfile();
        foreach (var link in Intranet.Navigation)
            Assert.NotEqual("Page introuvable", Intranet.Open(link.Address, profile).Title);
        var outside = Intranet.Open("https://example.com", profile);
        Assert.Equal("Page introuvable", outside.Title);
        Assert.Contains(outside.Paragraphs, p => p.Contains("aucun accès à Internet"));
    }

    [Fact]
    public void NotesSurviveASaveAndAreCapped()
    {
        var profile = new OperatorProfile { Notes = "piste : nul1d" };
        Assert.Equal("piste : nul1d", OperatorProfile.Deserialize(profile.Serialize()).Notes);
        var huge = new OperatorProfile { Notes = new string('x', OperatorProfile.MaxNotes + 10) };
        Assert.Equal(OperatorProfile.MaxNotes, OperatorProfile.Deserialize(huge.Serialize()).Notes.Length);
    }
}
