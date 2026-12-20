using Ghost.Core.Operations;
using Ghost.Core.Shell;
using Xunit;

namespace Ghost.Core.Tests;

public sealed class OperationTests
{
    public static TheoryData<ulong> Seeds() => new() { 1UL, 7UL, 42UL, 2026UL, 0xDEADBEEFUL, ulong.MaxValue };

    private static string Run(OperationSession session, string input)
    {
        var result = session.Execute(input);
        Assert.True(result.IsSuccess, input + " => " + result.Output);
        return result.Output;
    }

    /// <summary>Solves the operation like a player would, using only the shell. Proves every seed is solvable from the evidence.</summary>
    [Theory]
    [MemberData(nameof(Seeds))]
    public void EverySeedIsSolvableWithShellCommandsAlone(ulong seed)
    {
        var op = new OperationSession(seed);
        var top = Run(op, "grep Failed /var/log/auth.log | grep -oE 'from [0-9.]+' | sort | uniq -c | sort -rn | head -n 2").Split('\n');
        var attacker = top[0].Trim().Split(' ')[^1];
        var runnerUpCount = int.Parse(top[1].Trim().Split(' ')[0]);
        Assert.True(int.Parse(top[0].Trim().Split(' ')[0]) > runnerUpCount * 3, "attacker must stand out from noise");

        var breach = Run(op, $"grep Accepted /var/log/auth.log | grep {attacker} | head -n 1");
        var fields = breach.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var account = fields[Array.IndexOf(fields, "for") + 1];
        var time = fields[2];
        var failures = Run(op, $"grep Failed /var/log/auth.log | grep -c {attacker}");

        Assert.Contains("confirmé", Run(op, $"submit 1 {attacker}"));
        Assert.Contains("confirmé", Run(op, $"submit 2 {account}"));
        Assert.Contains("confirmé", Run(op, $"submit 3 {time}"));
        Assert.Contains("Toutes les preuves sont établies", Run(op, $"submit 4 {failures}"));
        Assert.True(op.Completed);
        Assert.Equal(1000, op.Report().Score);
    }

    [Fact]
    public void SameSeedSameWorldDifferentSeedDifferentAttack()
    {
        string Log(ulong s) => new OperationSession(s).Execute("cat /var/log/auth.log").Output;
        Assert.Equal(Log(5), Log(5));
        Assert.NotEqual(Log(5), Log(6));
    }

    [Fact]
    public void OnlyDocumentationAddressesAppear()
    {
        var log = new OperationSession(99).Execute("cat /var/log/auth.log").Output;
        foreach (var address in System.Text.RegularExpressions.Regex.Matches(log, @"\b\d+\.\d+\.\d+\.\d+\b").Select(m => m.Value))
            Assert.True(address.StartsWith("192.0.2.") || address.StartsWith("198.51.100.") ||
                        address.StartsWith("203.0.113.") || address.StartsWith("10.20.0."), address);
    }

    [Fact]
    public void WrongAnswersAndHintsCostPoints()
    {
        var op = new OperationSession(3);
        Assert.Contains("ne confirment pas", Run(op, "submit 1 192.0.2.1"));
        Assert.StartsWith("Indice 1/", Run(op, "hint 1"));
        Assert.Equal(1, op.Objectives()[0].WrongAttempts);
        Assert.Equal(0, op.Report().Score);
    }

    [Fact]
    public void ExpertModeHasNoHints()
    {
        var op = new OperationSession(3, OperationMode.Expert);
        Assert.Equal(ShellStatus.PermissionDenied, op.Execute("hint 1").Status);
    }

    [Fact]
    public void CheckpointReplaysToTheSameState()
    {
        var op = new OperationSession(11);
        var attacker = op.Scenario.Objectives[0].Expected;
        Run(op, "submit 1 198.51.100.250");
        Run(op, "hint 2");
        Run(op, $"submit 1 {attacker}");
        Assert.True(OperationSession.TryRestore(op.Checkpoint(), out var restored));
        Assert.Equal(op.Report(), restored!.Report());
        Assert.Equal(op.Objectives(), restored.Objectives());
    }

    [Fact]
    public void TamperedCheckpointIsRejected()
    {
        var bad = new OperationCheckpoint("OP-01", 1, OperationMode.Guided, new[] { new OperationJournalEntry("submit", "99", "x") });
        Assert.False(OperationSession.TryRestore(bad, out _));
        Assert.False(OperationSession.TryRestore(bad with { OperationId = "OP-XX", Journal = Array.Empty<OperationJournalEntry>() }, out _));
    }

    [Fact]
    public void SystemFilesStayReadOnlyAndHostIsUnreachable()
    {
        var op = new OperationSession(1);
        Assert.False(op.Execute("rm /var/log/auth.log").IsSuccess);
        Assert.False(op.Execute("echo effacé > /var/log/auth.log").IsSuccess);
        Assert.True(op.Execute("cat /var/log/auth.log > /tmp/x").IsSuccess);
        Assert.Equal(op.Execute("cat /var/log/auth.log").Output, op.Execute("cat /tmp/x").Output);
        Assert.False(op.Execute("ssh 203.0.113.7").IsSuccess);
        Assert.Equal("kivu-gw", op.Execute("cat /etc/hostname").Output);
    }
}
