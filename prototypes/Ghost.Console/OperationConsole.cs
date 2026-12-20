using Ghost.Core.Mentor;
using Ghost.Core.Operations;
using Ghost.Mentor.Claude;

namespace Ghost.ConsolePrototype;

/// <summary>Text-mode preview of OP-01 Night Shift. Optional arguments: --seed N, --expert.</summary>
internal static class OperationConsole
{
    public static void Run(string[] args)
    {
        var seedIndex = Array.IndexOf(args, "--seed");
        var seed = seedIndex >= 0 && seedIndex + 1 < args.Length && ulong.TryParse(args[seedIndex + 1], out var s)
            ? s : (ulong)DateTime.UtcNow.Ticks;
        var mode = args.Contains("--expert", StringComparer.Ordinal) ? OperationMode.Expert : OperationMode.Guided;
        var op = new OperationSession(seed, mode);
        var mentor = new HybridMentor(ClaudeMentor.FromEnvironment());

        Console.WriteLine($"GHOST // {op.Scenario.Id} {op.Scenario.Title}  (seed {seed}, {mode})");
        Console.WriteLine("SIMULATION / OFFLINE / fictional systems only");
        Console.WriteLine(op.Scenario.Briefing);
        Console.WriteLine("Start with: cat brief.txt   Then: objectives, help. Ask the mentor: ask <question>. Type exit to leave.");
        Console.WriteLine(mentor.RemoteEnabled ? "Mentor: Claude (online), offline rules as fallback." : "Mentor: offline rules. Set GHOST_MENTOR=claude to use Claude.");
        while (true)
        {
            Console.Write($"operator@kivu-gw:{op.WorkingDirectory}$ ");
            var input = Console.ReadLine();
            if (input is null || input.Trim() == "exit") break;
            if (input.Trim().Length == 0) continue;
            if (input.StartsWith("ask ", StringComparison.Ordinal))
            {
                var reply = mentor.AskAsync(op.MentorContext(input[4..].Trim())).GetAwaiter().GetResult();
                if (reply.Notice is not null) Console.WriteLine($"({reply.Notice})");
                Console.WriteLine($"Echo: {reply.Text}");
                continue;
            }
            Console.WriteLine(op.Execute(input).Output);
            if (op.Completed && input.StartsWith("submit", StringComparison.Ordinal))
                Console.WriteLine(op.Execute("report").Output);
        }
    }
}
