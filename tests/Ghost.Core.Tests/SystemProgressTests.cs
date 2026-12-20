using Ghost.Core.Station;
using Xunit;

namespace Ghost.Core.Tests;

public class SystemProgressTests
{
    private static void Complete(OperatorProfile p, int count)
    {
        foreach (var d in MissionCatalog.All.Take(count)) p.Missions[d.Id] = new MissionRecord { Runs = 1, Completions = 1 };
    }

    [Fact]
    public void UpdatesArriveWithClosedCasesOnlyOnce()
    {
        var p = new OperatorProfile();
        Assert.Empty(SystemProgress.Install(p));
        Complete(p, 3);
        var fresh = SystemProgress.Install(p);
        Assert.Equal(new[] { "4.3", "4.4" }, fresh.Select(u => u.Version));
        Assert.Equal("4.4", p.OsVersion);
        Assert.Empty(SystemProgress.Install(p));
        Assert.Contains(SystemProgress.Available(p), a => a.Name == "Néon");
        Assert.DoesNotContain(SystemProgress.Available(p), a => a.Name == "Polaire");
        p.Settings.Wallpaper = "Polaire";
        Assert.Equal("Nuit", SystemProgress.CurrentAmbience(p).Name);
    }

    [Fact]
    public void ExistingSavesKeepWorkingAndCatchUp()
    {
        // A save from before this version has no OsVersion, achievements or discoveries.
        const string old = "{\"Version\":1,\"Onboarded\":true,\"Guidance\":1,\"Missions\":{\"OP-01\":{\"Runs\":1,\"Completions\":1}}}";
        var p = OperatorProfile.Deserialize(old);
        Assert.True(p.Onboarded);
        Assert.Equal("4.2", p.OsVersion);
        Assert.Empty(p.Achievements);
        Assert.Equal("Nuit", p.Settings.Wallpaper);
        Assert.Equal("lubumbashi", p.Settings.Background);
        Assert.Equal("Classique", p.Settings.SoundTheme);
        Assert.Equal("4.3", Assert.Single(SystemProgress.Install(p)).Version);
        Assert.Contains(SystemProgress.Award(p, new DateTime(2026, 12, 20)), a => a.Id == "premiere-garde");
    }

    [Fact]
    public void SecretAchievementsComeFromTheOperatorsMachine()
    {
        var p = new OperatorProfile { Callsign = "KERA-7" };
        var home = new HomeStation(p.Callsign, Array.Empty<string>(), DateTime.Now);
        home.Discovered += d => { if (!p.Discoveries.Contains(d)) p.Discoveries.Add(d); };
        home.Execute("cat .releve/note-precedente.txt");
        home.Execute("journalctl -p err");
        home.Execute("ps");
        Assert.Equal(new[] { "releve", "signature" }, p.Discoveries);
        home.Execute("ps aux");
        var earned = SystemProgress.Award(p, new DateTime(2026, 12, 20)).Select(a => a.Id).ToArray();
        Assert.Equal(new[] { "releve", "signature", "fantome" }, earned);
        Assert.Empty(SystemProgress.Award(p, DateTime.Now));
        Assert.Contains("✓ Il y a un fantôme", string.Join("\n", Intranet.Open("intranet://ghost/succes", p).Paragraphs));
    }

    [Fact]
    public void PersonalizationIsAvailableFromTheStartAndGrowsWithUpdates()
    {
        var p = new OperatorProfile();
        Assert.True(SystemProgress.Backgrounds.Count(b => SystemProgress.Unlocked(p, b.Version)) >= 5);
        Assert.True(SystemProgress.Available(p).Count >= 2);
        Assert.Equal(2, SystemProgress.SoundThemes.Count(t => SystemProgress.Unlocked(p, t.Version)));
        p.Settings.Background = "aurore";
        Assert.Equal("lubumbashi", SystemProgress.CurrentBackground(p).Id);
        p.Settings.Background = "circuit";
        Assert.Equal("circuit", SystemProgress.CurrentBackground(p).Id);
        Complete(p, 8);
        SystemProgress.Install(p);
        Assert.All(SystemProgress.Backgrounds, b => Assert.True(SystemProgress.Unlocked(p, b.Version)));
        p.Settings.SoundTheme = "Rétro";
        Assert.Equal("Rétro", SystemProgress.CurrentSoundTheme(p).Name);
        // Every locked item names the update that brings it.
        foreach (var b in SystemProgress.Backgrounds.Where(b => b.Version is not null)) Assert.StartsWith("Mise à jour", SystemProgress.Requirement(b.Version));
        var bad = OperatorProfile.Deserialize("{\"Version\":1,\"Settings\":{\"Background\":\"../../etc\",\"SoundTheme\":\"x\"}}");
        Assert.Equal("lubumbashi", bad.Settings.Background);
        Assert.Equal("Classique", bad.Settings.SoundTheme);
    }
}
