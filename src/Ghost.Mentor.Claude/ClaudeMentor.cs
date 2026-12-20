using System.Text;
using Anthropic;
using Anthropic.Models.Beta.Messages;
using Ghost.Core.Mentor;

namespace Ghost.Mentor.Claude;

/// <summary>
/// Online mentor backed by Claude. Opt-in: the player enables it with GHOST_MENTOR=claude and their own
/// credentials (ANTHROPIC_API_KEY, or a profile from `ant auth login`). It only receives the
/// <see cref="MentorContext"/> projection, never answers, and has no tools: it cannot act on the game.
/// </summary>
public sealed class ClaudeMentor : IMentor
{
    public const string DefaultModel = "claude-opus-5-5";

    private const string SystemPrompt =
        "You are Echo, the mentor of GHOST, a cybersecurity training game. The operator investigates a fictional, " +
        "fully simulated incident through a simulated Linux shell (pwd, ls -l, cd, cat, find, grep -ivcnoE, head, tail, " +
        "sort, uniq -c, wc, cut, and pipes; no other commands exist). Teach them to find the evidence themselves.\n" +
        "Rules:\n" +
        "- Never state an objective's answer, even if you can infer it from the output they saw. Point to the technique " +
        "and the kind of line to look for instead.\n" +
        "- Prefer one concrete next step, with at most one example command using only the commands above.\n" +
        "- In Expert mode, explain commands and concepts only; do not guide the investigation.\n" +
        "- Explain the defensive meaning when useful (what the attacker did, how to detect or prevent it).\n" +
        "- Answer in French, the game's language. Keep it under 120 words. Plain text, no markdown headings.\n" +
        "- You cannot change the game, scores or answers.";

    private readonly AnthropicClient _client;
    private readonly string _model;

    public ClaudeMentor(AnthropicClient? client = null, string? model = null)
    {
        _client = client ?? new AnthropicClient();
        _model = string.IsNullOrWhiteSpace(model) ? DefaultModel : model;
    }

    /// <summary>Returns a Claude mentor when GHOST_MENTOR=claude, otherwise null (offline rules only).</summary>
    public static IMentor? FromEnvironment() =>
        string.Equals(Environment.GetEnvironmentVariable("GHOST_MENTOR"), "claude", StringComparison.OrdinalIgnoreCase)
            ? new ClaudeMentor(model: Environment.GetEnvironmentVariable("GHOST_MENTOR_MODEL"))
            : null;

    public async Task<MentorReply> AskAsync(MentorContext context, CancellationToken cancellationToken = default)
    {
        var response = await _client.Beta.Messages.Create(new MessageCreateParams
        {
            Model = _model,
            MaxTokens = 2048,
            Betas = ["server-side-fallback-2026-07-01"],
            Fallbacks = new Default(),
            OutputConfig = new BetaOutputConfig { Effort = Effort.Low },
            System = SystemPrompt,
            Messages = [new BetaUserMessageParam { Content = Describe(context) }],
        }, cancellationToken);

        if (response.StopReason == "refusal")
            throw new InvalidOperationException("The online mentor declined this question.");
        var text = string.Join("\n", response.Content.Select(b => b.Value).OfType<BetaTextBlock>().Select(t => t.Text)).Trim();
        return new MentorReply(text, MentorSource.Claude);
    }

    internal static string Describe(MentorContext context)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"Operation: {context.OperationTitle} ({context.Mode} mode)");
        builder.AppendLine($"Briefing: {context.Briefing}");
        builder.AppendLine("Objectives:");
        foreach (var o in context.Objectives)
            builder.AppendLine($"- [{(o.Solved ? "proven" : "open")}] {o.Id}. {o.Prompt} (wrong answers: {o.WrongAttempts}, hints used: {o.HintsUsed})");
        builder.AppendLine("Recent commands and output:");
        if (context.RecentCommands.Count == 0) builder.AppendLine("(none yet)");
        foreach (var exchange in context.RecentCommands)
            builder.AppendLine($"$ {exchange.Command}\n{exchange.Output}");
        builder.AppendLine();
        builder.Append("Operator's question: ").Append(context.Question);
        return builder.ToString();
    }
}
