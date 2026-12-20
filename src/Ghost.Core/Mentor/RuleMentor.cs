using Ghost.Core.Operations;

namespace Ghost.Core.Mentor;

/// <summary>
/// Deterministic offline mentor. Explains shell commands, and in Guided mode suggests the next kind of step
/// from what the operator has already done. It never gives an answer.
/// </summary>
public sealed class RuleMentor : IMentor
{
    private static readonly (string Command, string Explanation)[] Commands =
    {
        ("grep", "grep PATTERN [file] keeps the lines containing PATTERN. -i ignores case, -v inverts, -c counts, -n numbers lines, -o prints only the matching part, -E enables regular expressions."),
        ("uniq", "uniq collapses identical neighbouring lines; uniq -c prefixes each with its count. Sort first so equal lines are neighbours: sort | uniq -c."),
        ("sort", "sort orders lines. -n sorts numerically, -r reverses, -u drops duplicates. sort -rn after uniq -c puts the most frequent first."),
        ("cut", "cut -d ' ' -f 3 keeps the third space-separated field of each line. Several fields: -f 1,3 or -f 2-4."),
        ("head", "head -n N shows the first N lines; tail -n N the last N."),
        ("tail", "tail -n N shows the last N lines; head -n N the first N."),
        ("wc", "wc -l counts lines. Combined with grep it answers 'how many'."),
        ("find", "find PATH -name 'PATTERN' -type f lists matching files under PATH."),
        ("ls", "ls -l shows permissions, owner, group and size of each entry."),
        ("pipe", "The | sends one command's output into the next: cat file | grep x | wc -l.")
    };

    public Task<MentorReply> AskAsync(MentorContext context, CancellationToken cancellationToken = default)
    {
        var question = context.Question.ToLowerInvariant();
        var words = question.Split(question.Where(c => !char.IsAsciiLetterOrDigit(c)).Distinct().ToArray(),
            StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
        var explained = Commands.Where(c => words.Contains(c.Command) ||
                                            (c.Command == "pipe" && (question.Contains('|') || words.Contains("pipeline"))))
            .Select(c => c.Explanation).ToArray();
        if (explained.Length > 0) return Reply(string.Join("\n", explained));

        if (context.Mode == OperationMode.Expert)
            return Reply("Expert mode: I can explain commands (ask about grep, sort, uniq, cut...), but not guide the investigation.");

        var next = context.Objectives.FirstOrDefault(o => !o.Solved);
        if (next is null) return Reply("Every finding is proven. Type report to see your result.");
        var commands = context.RecentCommands.Select(c => c.Command).ToArray();
        if (!commands.Any(c => c.Contains("brief", StringComparison.Ordinal)))
            return Reply("Start with the mandate: cat brief.txt, then objectives.");
        if (!commands.Any(c => c.Contains("/var/log", StringComparison.Ordinal) || c.Contains("auth.log", StringComparison.Ordinal)))
            return Reply("The evidence is in the logs. Look around /var/log with ls -l, then read the first lines with head.");
        if (!commands.Any(c => c.Contains('|')))
            return Reply("The log is too long to read line by line. Filter it: grep a keyword, then chain more commands with |.");
        if (next.WrongAttempts >= 2)
            return Reply($"Two answers to objective {next.Id} were not supported. Re-read the exact line your answer comes from; copy values exactly as the log writes them.");
        return Reply($"Next: objective {next.Id}. {next.Prompt} Decide which log lines would prove it, filter to exactly those, then submit.");
    }

    private static Task<MentorReply> Reply(string text) => Task.FromResult(new MentorReply(text, MentorSource.Rules));
}
