using Ghost.Core.Station;
using Xunit;

namespace Ghost.Core.Tests;

public class NullFinaleTests
{
    private static OperatorProfile Veteran()
    {
        var p = new OperatorProfile { Callsign = "KERA-7" };
        foreach (var d in MissionCatalog.All) p.Missions[d.Id] = new MissionRecord { Runs = 1, Completions = 1 };
        return p;
    }

    [Fact]
    public void TheFinaleWaitsForEveryCase()
    {
        var p = new OperatorProfile();
        Assert.False(new NullFinale(p).Begin());
        var home = new HomeStation("kera-7", Array.Empty<string>(), DateTime.Now, new NullFinale(p));
        Assert.DoesNotContain("6660", home.Execute("ps aux").Output);
        Assert.Equal("Aucun incident ouvert sur ce poste.", home.Execute("enquete").Output);
    }

    [Fact]
    public void TheOperatorDefendsTheirOwnStationWithOrdinaryTools()
    {
        var p = Veteran();
        var finale = new NullFinale(p);
        Assert.True(finale.Begin());
        Assert.False(finale.Begin());
        var home = new HomeStation(p.Callsign, p.Missions.Keys.ToArray(), DateTime.Now, finale);

        // The evidence is all on the machine: process list, journal, service file.
        var pid = home.Execute("ps aux | grep nul1d | grep -v defunct | awk '{print $2}'").Output;
        Assert.Equal("6660", pid);
        Assert.Contains("ghost-siem-plugin.service", home.Execute("journalctl -g plugin").Output);
        Assert.Contains("/etc/systemd/system/ghost-siem-plugin.service", home.Execute("grep -rl nul1d /etc/systemd/system").Output);
        var relay = home.Execute("journalctl -u firewall | grep -o 'dst=[0-9.]*' | sort -u | cut -d= -f2").Output;
        Assert.Equal(NullFinale.Relay, relay);

        Assert.False(home.Execute("signaler 1 1402").IsSuccess);
        Assert.True(home.Execute("signaler 1 " + pid).IsSuccess);
        Assert.True(home.Execute("signaler 2 " + NullFinale.Persistence).IsSuccess);
        Assert.True(home.Execute("signaler 3 " + relay).IsSuccess);
        // Stopping the process first fails: its service restarts it. Persistence comes first.
        Assert.Contains("Restart=always", home.Execute("kill 6660").Output);
        Assert.False(home.Execute("quarantaine " + NullFinale.Binary).IsSuccess);
        Assert.True(home.Execute("quarantaine " + NullFinale.Persistence).IsSuccess);
        Assert.False(finale.Done);
        Assert.True(home.Execute("kill 6660").IsSuccess);
        Assert.True(finale.Done);
        Assert.Equal(2, p.FinaleStage);
        Assert.DoesNotContain("6660", home.Execute("ps aux").Output);
        Assert.Contains("[x] 3.", home.Execute("enquete").Output);
        Assert.Contains(SystemProgress.Award(p, DateTime.Now), a => a.Id == "derniere-garde");
    }

    [Fact]
    public void FinaleProgressSurvivesASave()
    {
        var p = Veteran();
        var finale = new NullFinale(p);
        finale.Begin();
        var home = new HomeStation(p.Callsign, p.Missions.Keys.ToArray(), DateTime.Now, finale);
        home.Execute("signaler 1 6660");
        home.Execute("quarantaine " + NullFinale.Persistence);
        var loaded = OperatorProfile.Deserialize(p.Serialize());
        Assert.Equal(1, loaded.FinaleStage);
        Assert.Equal(new[] { "1", "quarantaine" }, loaded.FinaleFound);
        // After a restart the service file is gone from the machine.
        var again = new HomeStation(loaded.Callsign, loaded.Missions.Keys.ToArray(), DateTime.Now, new NullFinale(loaded));
        Assert.False(again.Execute("cat " + NullFinale.Persistence).IsSuccess);
    }
}
