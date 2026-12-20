using Ghost.Core.Mentor;
using Ghost.Core.Operations;
using Xunit;

namespace Ghost.Core.Tests;

public sealed class MentorTests
{
    private sealed class FakeMentor(Func<CancellationToken, Task<MentorReply>> answer) : IMentor
    {
        public int Calls { get; private set; }
        public Task<MentorReply> AskAsync(MentorContext context, CancellationToken cancellationToken = default)
        {
            Calls++;
            return answer(cancellationToken);
        }
    }

    private static async Task<string> Ask(OperationSession op, string question) =>
        (await new RuleMentor().AskAsync(op.MentorContext(question), TestContext.Current.CancellationToken)).Text;

    [Fact]
    public async Task RulesGuideStepByStepWithoutAnswers()
    {
        var op = new OperationSession(4);
        Assert.Contains("cat brief.txt", await Ask(op, "what now?"));
        op.Execute("cat brief.txt");
        Assert.Contains("/var/log", await Ask(op, "what now?"));
        op.Execute("head -n 3 /var/log/auth.log");
        Assert.Contains("|", await Ask(op, "what now?"));
        op.Execute("grep Failed /var/log/auth.log | wc -l");
        var advice = await Ask(op, "what now?");
        Assert.Contains("objectif : 1", advice);
        foreach (var objective in op.Scenario.Objectives)
            Assert.DoesNotContain(objective.Expected, advice);
    }

    [Theory]
    [InlineData("how does uniq work?", "uniq -c")]
    [InlineData("comment utiliser grep ?", "-i ignore la casse")]
    [InlineData("what is a pipeline", "Le |")]
    public async Task RulesExplainCommands(string question, string expected) =>
        Assert.Contains(expected, await Ask(new OperationSession(1), question));

    [Fact]
    public async Task WordsContainingCommandNamesAreNotMistaken() =>
        Assert.DoesNotContain("ls -l", await Ask(new OperationSession(1), "what else should I do?"));

    [Fact]
    public async Task ExpertModeOnlyExplainsCommands()
    {
        var op = new OperationSession(1, OperationMode.Expert);
        Assert.Contains("Mode Expert", await Ask(op, "what next?"));
        Assert.Contains("uniq -c", await Ask(op, "explain uniq"));
    }

    [Fact]
    public void ContextNeverCarriesExpectedAnswers()
    {
        var op = new OperationSession(8);
        var context = op.MentorContext("help");
        var visible = string.Join("\n", context.Objectives.Select(o => o.Prompt)) + context.Briefing + context.OperationTitle;
        foreach (var objective in op.Scenario.Objectives)
            Assert.DoesNotContain(objective.Expected, visible);
    }

    [Fact]
    public void ContextKeepsOnlyRecentBoundedHistory()
    {
        var op = new OperationSession(8);
        for (var i = 0; i < 12; i++) op.Execute("cat /var/log/auth.log");
        var context = op.MentorContext("?");
        Assert.Equal(8, context.RecentCommands.Count);
        Assert.All(context.RecentCommands, c => Assert.True(c.Output.Length <= 1510));
    }

    [Fact]
    public async Task HybridWithoutRemoteUsesRules()
    {
        var reply = await new HybridMentor().AskAsync(new OperationSession(1).MentorContext("next?"), TestContext.Current.CancellationToken);
        Assert.Equal(MentorSource.Rules, reply.Source);
        Assert.Null(reply.Notice);
    }

    [Fact]
    public async Task HybridPrefersRemote()
    {
        var remote = new FakeMentor(_ => Task.FromResult(new MentorReply("from claude", MentorSource.Claude)));
        var reply = await new HybridMentor(remote).AskAsync(new OperationSession(1).MentorContext("next?"), TestContext.Current.CancellationToken);
        Assert.Equal("from claude", reply.Text);
    }

    [Fact]
    public async Task HybridFallsBackOnFailureOrRefusal()
    {
        var failing = new FakeMentor(_ => throw new InvalidOperationException("declined"));
        var reply = await new HybridMentor(failing).AskAsync(new OperationSession(1).MentorContext("next?"), TestContext.Current.CancellationToken);
        Assert.Equal(MentorSource.Rules, reply.Source);
        Assert.Contains("indisponible", reply.Notice);
    }

    [Fact]
    public async Task HybridFallsBackOnTimeout()
    {
        var slow = new FakeMentor(async token => { await Task.Delay(Timeout.Infinite, token); return null!; });
        var reply = await new HybridMentor(slow, TimeSpan.FromMilliseconds(50)).AskAsync(new OperationSession(1).MentorContext("next?"), TestContext.Current.CancellationToken);
        Assert.Equal(MentorSource.Rules, reply.Source);
        Assert.Contains("trop de temps", reply.Notice);
    }

    [Fact]
    public async Task HybridFallsBackOnEmptyAnswer()
    {
        var empty = new FakeMentor(_ => Task.FromResult(new MentorReply(" ", MentorSource.Claude)));
        var reply = await new HybridMentor(empty).AskAsync(new OperationSession(1).MentorContext("next?"), TestContext.Current.CancellationToken);
        Assert.Equal(MentorSource.Rules, reply.Source);
    }
}
