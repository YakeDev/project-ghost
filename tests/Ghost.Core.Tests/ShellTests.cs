using Ghost.Core.Missions;
using Ghost.Core.Presentation;
using Ghost.Core.Shell;
using Ghost.Core.Terminal;
using Ghost.Core.World;
using Xunit;

namespace Ghost.Core.Tests;

public sealed class ShellParserTests
{
    [Theory]
    [InlineData("ls", 1)]
    [InlineData("cat a | grep x", 2)]
    [InlineData("cat a|grep x|wc -l", 3)]
    [InlineData("grep 'two words' file", 1)]
    public void ParsesPipelines(string input, int stages)
    {
        Assert.True(ShellParser.TryParse(input, out var line, out _));
        Assert.Equal(stages, line.Stages.Count);
    }

    [Fact]
    public void QuotesAreLiteral()
    {
        Assert.True(ShellParser.TryParse("grep \"a | b; $(x)\" f", out var line, out _));
        Assert.Equal(new[] { "grep", "a | b; $(x)", "f" }, line.Stages[0]);
    }

    [Theory]
    [InlineData("pwd; ls")]
    [InlineData("pwd && ls")]
    [InlineData("cat a > b")]
    [InlineData("cat < a")]
    [InlineData("echo $(whoami)")]
    [InlineData("echo `whoami`")]
    [InlineData("ls &")]
    [InlineData("ls |")]
    [InlineData("| ls")]
    [InlineData("ls || pwd")]
    [InlineData("grep 'open")]
    [InlineData("pwd\nls")]
    [InlineData("")]
    [InlineData("   ")]
    public void RefusesEverythingButPipes(string input) =>
        Assert.False(ShellParser.TryParse(input, out _, out _));

    [Fact]
    public void BoundsInputPipelineAndArguments()
    {
        Assert.False(ShellParser.TryParse(new string('a', ShellParser.MaxInputLength + 1), out _, out _));
        Assert.False(ShellParser.TryParse(string.Join(" | ", Enumerable.Repeat("ls", ShellParser.MaxStages + 1)), out _, out _));
        Assert.False(ShellParser.TryParse("ls " + string.Join(" ", Enumerable.Repeat("x", ShellParser.MaxArguments + 1)), out _, out _));
    }
}

public sealed class TextCommandTests
{
    private const string Log =
        "T01 login failed user=root ip=203.0.113.7\n" +
        "T02 login ok user=mira ip=198.51.100.4\n" +
        "T03 login failed user=admin ip=203.0.113.7\n" +
        "T04 login failed user=root ip=203.0.113.9\n" +
        "T05 Login FAILED user=guest ip=203.0.113.7";

    private static readonly CommandShell Shell = new(null, TextCommands.All.Append(
        new DelegateCommand("log", "log", _ => ShellResult.Ok(Log))));

    private static string Run(string input)
    {
        var result = Shell.Execute(input);
        Assert.True(result.IsSuccess, result.Output);
        return result.Output;
    }

    [Fact] public void GrepIsLiteralAndCaseSensitive() => Assert.Equal(3, Run("log | grep failed").Split('\n').Length);
    [Fact] public void GrepIgnoreCase() => Assert.Equal("4", Run("log | grep -ic failed"));
    [Fact] public void GrepInvert() => Assert.Equal("T02 login ok user=mira ip=198.51.100.4", Run("log | grep -iv failed"));
    [Fact] public void GrepLineNumbers() => Assert.StartsWith("2:T02", Run("log | grep -n ok"));
    [Fact] public void GrepRegexUsesNonBacktrackingEngine() => Assert.Equal("2", Run("log | grep -cE 'user=(root|admin) ip=203\\.0\\.113\\.7'"));
    [Fact] public void GrepNoMatchIsEmpty() => Assert.Equal("", Run("log | grep absent"));
    [Fact] public void HeadAndTail()
    {
        Assert.Equal("T01 login failed user=root ip=203.0.113.7", Run("log | head -n 1"));
        Assert.StartsWith("T04", Run("log | tail -2"));
    }

    [Fact]
    public void CountsAttackersWithClassicPipeline() =>
        Assert.Equal("      3 203.0.113.7\n      1 203.0.113.9",
            Run("log | grep -i failed | cut -d = -f 3 | sort | uniq -c | sort -rn"));

    [Fact] public void WordCount() => Assert.Equal("5", Run("log | wc -l"));
    [Fact] public void SortReverseNumeric() => Assert.Equal("10\n9\n1", new CommandShell(null, TextCommands.All.Append(new DelegateCommand("n", "n", _ => ShellResult.Ok("9\n10\n1")))).Execute("n | sort -rn").Output);

    [Theory]
    [InlineData("log | grep")]
    [InlineData("log | head -n many")]
    [InlineData("log | cut -f 0")]
    [InlineData("log | grep -E '('")]
    [InlineData("log | sort -z")]
    [InlineData("grep x")]
    [InlineData("curl example.com")]
    public void RejectsBadUsage(string input) => Assert.False(Shell.Execute(input).IsSuccess);
}

public sealed class WorldShellTests
{
    private static WorldTerminal Terminal() => new(new VirtualWorld());

    [Fact]
    public void LongListingShowsPermissions()
    {
        var output = Terminal().Execute("ls -l /shared").Output;
        Assert.Contains("-rw-r----- system   analysts", output);
        Assert.Contains("private.txt", output);
    }

    [Fact]
    public void FindRespectsDirectoryPermissions()
    {
        var output = Terminal().Execute("find / -type f").Output;
        Assert.Contains("/etc/world.txt", output);
        Assert.DoesNotContain("/restricted/hidden.txt", output);
    }

    [Fact]
    public void FindByName() => Assert.Equal("/home/operator/brief.txt", Terminal().Execute("find /home -name 'b*.txt'").Output);

    [Fact]
    public void PipesFilesIntoFilters() =>
        Assert.Equal("1", Terminal().Execute("cat /etc/world.txt | grep -c GENESIS").Output);

    [Fact]
    public void PermissionStillAppliesInsidePipelines() =>
        Assert.Equal(WorldStatus.PermissionDenied, Terminal().Execute("cat /shared/private.txt | wc -l").Status);

    [Fact]
    public void HostPathsAreNeverResolved() =>
        Assert.False(Terminal().Execute("cat /etc/passwd").IsSuccess);
}

public sealed class OperationsShellTests
{
    [Fact]
    public void MissionVerbsComposeWithFilters()
    {
        var campaign = new GenesisCampaign();
        Assert.True(campaign.Apply(new("GEN-01", CampaignActionKind.Accept, Difficulty.Standard)).Success);
        var count = OperationsShell.Execute(campaign, "GEN-01", "ls | wc -l");
        Assert.Equal(TerminalStatus.Success, count.Status);
        Assert.Equal("2", count.Output);
        Assert.Contains("Filters:", OperationsShell.Execute(campaign, "GEN-01", "help").Output);
    }

    [Fact]
    public void ChainingOperatorsAreRefused()
    {
        var campaign = new GenesisCampaign();
        Assert.True(campaign.Apply(new("GEN-01", CampaignActionKind.Accept, Difficulty.Standard)).Success);
        Assert.Equal(TerminalStatus.InvalidInput, OperationsShell.Execute(campaign, "GEN-01", "ls; cat brief.txt").Status);
    }
}

public sealed class GrepOnlyMatchingTests
{
    [Fact]
    public void PrintsEachMatch()
    {
        var shell = new CommandShell(null, TextCommands.All.Append(new DelegateCommand("x", "x", _ => ShellResult.Ok("a 1.2.3.4 b 5.6.7.8\nnone"))));
        Assert.Equal("1.2.3.4\n5.6.7.8", shell.Execute("x | grep -oE '[0-9]+(\\.[0-9]+){3}'").Output);
        Assert.False(shell.Execute("x | grep -ov a").IsSuccess);
    }
}
