using Ghost.Core.Station;
using Xunit;

namespace Ghost.Core.Tests;

public class EvidenceTests
{
    private static (EvidenceIndex Index, string Attacker, string Log) NightShift()
    {
        var b = NightShiftMission.Instance.Build(7);
        var attacker = b.Scenario.Objectives[0].Expected;
        return (new EvidenceIndex(b.Scenario.Files), attacker, b.Scenario.Files.First(f => f.Path == "/var/log/auth.log").Content);
    }

    [Fact]
    public void EveryMissionLogParsesWithATimeForMostLines()
    {
        foreach (var d in MissionCatalog.All)
        {
            var index = new EvidenceIndex(d.Build(3).Scenario.Files);
            Assert.NotEmpty(index.Events);
            Assert.True(index.Events.Count(e => e.At is not null) >= index.Events.Count * 9 / 10, d.Id + " has unparsed dates");
            Assert.True(index.Events.Zip(index.Events.Skip(1)).All(p => (p.First.At ?? DateTime.MaxValue) <= (p.Second.At ?? DateTime.MaxValue)), d.Id + " is not in time order");
        }
    }

    [Fact]
    public void SiemQueriesMatchWhatGrepFinds()
    {
        var (index, attacker, log) = NightShift();
        var expected = log.Split('\n').Count(l => l.Contains(attacker) && l.Contains("Failed password"));
        var hits = Siem.Search(index, $"ip:{attacker} Failed process:sshd", out var error);
        Assert.Equal("", error);
        Assert.Equal(expected, hits.Count);
        Assert.All(hits, h => Assert.Equal("sshd", h.Process));
        Assert.Equal(attacker, Siem.Top(Siem.Search(index, "Failed", out _), "src", 1)[0].Value);
        Assert.DoesNotContain(Siem.Search(index, $"ip:{attacker} -Failed", out _), h => h.Raw.Contains("Failed"));
        Assert.Equal(hits.Count, Siem.Timeline(hits).Sum());
        Assert.All(Siem.Search(index, "user:root", out _), h => Assert.Equal("root", h.Fields["user"]));
    }

    [Fact]
    public void FieldsComeFromAllThreeLogFormats()
    {
        var apache = EvidenceIndex.Parse(0, "/var/log/apache2/access.log", "203.0.113.33 - - [19/Dec/2026:03:33:33 +0000] \"GET /admin HTTP/1.1\" 404 196 \"-\" \"curl/8\"");
        Assert.Equal(new DateTime(2026, 12, 19, 3, 33, 33), apache.At);
        Assert.Equal("404", apache.Fields["status"]);
        Assert.Equal("/admin", apache.Fields["path"]);
        var windows = EvidenceIndex.Parse(0, "/var/log/windows/security.log", "2026-12-18T09:26:11Z SRV-DC01 EventID=4624 LogonType=3 TargetUser=noah SourceIp=10.20.0.150");
        Assert.Equal("SRV-DC01", windows.Host);
        Assert.Equal("4624", windows.Fields["EventID"]);
        var mail = EvidenceIndex.Parse(0, "/var/log/mail.log", "Dec 19 07:06:00 lumen-mx postfix/smtp[3527]: from=<yann@lumensante.org> status=delivered subject=\"Commande validée\"");
        Assert.Equal("postfix/smtp", mail.Process);
        Assert.Equal("yann@lumensante.org", mail.Fields["from"]);
        Assert.Equal("Commande validée", mail.Fields["subject"]);
    }

    [Fact]
    public void CaptureFiltersAndConversationsFollowTheLogs()
    {
        var (index, attacker, log) = NightShift();
        var packets = Capture.Build(index);
        var ssh = Capture.Filter(packets, $"ip.src=={attacker} && tcp.port==22", out var error);
        Assert.Equal("", error);
        Assert.Equal(log.Split('\n').Count(l => l.Contains("from " + attacker + " ")), ssh.Count);
        Assert.All(ssh, p => Assert.Equal("SSH", p.Protocol));
        Assert.Equal(Capture.Filter(packets, "proto==ssh", out _).Count, packets.Count);
        Assert.Equal(attacker, Capture.Conversations(packets)[0].Source);
        Assert.Empty(Capture.Filter(packets, "tcp.port=22", out error));
        Assert.Contains("Filtre incompris", error);
    }
}
