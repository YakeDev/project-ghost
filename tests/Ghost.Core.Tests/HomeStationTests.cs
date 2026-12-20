using Ghost.Core.Shell;
using Ghost.Core.Station;
using Xunit;

namespace Ghost.Core.Tests;

public class HomeStationTests
{
    private static HomeStation Station(params string[] done) => new("Kera-7", done, new DateTime(2026, 12, 20, 0, 58, 0));

    [Fact]
    public void TheCallsignNamesTheAccountAndTheMachine()
    {
        var home = Station();
        Assert.Equal("kera-7", home.User);
        Assert.Equal("poste-kera-7", home.Host);
        Assert.Equal("kera-7@poste-kera-7:~$", home.Prompt());
        Assert.Equal("poste-kera-7", home.Execute("hostname").Output);
        Assert.Equal("/home/kera-7", home.Execute("echo $HOME").Output);
        Assert.Equal("operateur", new HomeStation("", Array.Empty<string>(), DateTime.Now).User);
    }

    [Fact]
    public void TheHomeFolderHoldsGuidesAndIsWritable()
    {
        var home = Station();
        Assert.Contains("01-trier-une-alerte.md", home.Execute("ls Documents/fiches").Output);
        Assert.True(home.Execute("echo 'piste : nul1d' > piste.txt").IsSuccess);
        Assert.Equal("piste : nul1d", home.Execute("cat piste.txt").Output);
        Assert.False(home.Execute("echo x > /etc/hostname").IsSuccess);
        Assert.True(home.Execute("cd Documents").IsSuccess);
        Assert.Equal("kera-7@poste-kera-7:~/Documents$", home.Prompt());
        Assert.Contains("note-precedente.txt", home.Execute("ls -a ~/.releve").Output);
    }

    [Fact]
    public void JournalctlFiltersLikeTheRealOne()
    {
        var home = Station("OP-01");
        var all = home.Execute("journalctl").Output.Split('\n');
        Assert.True(all.Length >= 15);
        Assert.StartsWith("déc. 20 00:58:02 poste-kera-7 kernel[0]:", all[0]);
        Assert.Equal(2, home.Execute("journalctl -n 2").Output.Split('\n').Length);
        var errors = home.Execute("journalctl -p err").Output;
        Assert.Contains("4E 55 4C 4C", errors);
        Assert.DoesNotContain("Session graphique", errors);
        Assert.All(home.Execute("journalctl -u ghost-siem.service").Output.Split('\n'), l => Assert.Contains("ghost-siem[812]", l));
        Assert.Contains("OP-01", home.Execute("journalctl -g archivé").Output);
        Assert.Contains("nul1d", home.Execute("journalctl -r -n 5 | grep -i binaire").Output);
        Assert.False(home.Execute("journalctl -f").IsSuccess);
    }

    [Fact]
    public void ProcessesHideAZombieOnlyPsAuxShows()
    {
        var home = Station();
        Assert.DoesNotContain("nul1d", home.Execute("ps").Output);
        Assert.Contains("[nul1d] <defunct>", home.Execute("ps aux").Output);
        Assert.Contains("zombie", home.Execute("kill 4141").Output);
        Assert.False(home.Execute("kill 812").IsSuccess);
        Assert.Contains("1 zombie", home.Execute("top").Output);
        Assert.Contains("GHOST/OS 4.2", home.Execute("ghostfetch").Output);
    }

    [Fact]
    public void ShortcutsAskTheStationToOpenApplications()
    {
        var home = Station();
        var routes = new List<string>();
        home.Route += routes.Add;
        Assert.True(home.Execute("mission").IsSuccess);
        Assert.True(home.Execute("notes").IsSuccess);
        Assert.False(home.Execute("mission now").IsSuccess);
        Assert.Equal(new[] { "continue", "notes" }, routes);
    }
}
