using Ghost.Core.Operations;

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

        Console.WriteLine($"GHOST // {op.Scenario.Id} {op.Scenario.Title}  (seed {seed}, {mode})");
        Console.WriteLine("SIMULATION / OFFLINE / fictional systems only");
        Console.WriteLine(op.Scenario.Briefing);
        Console.WriteLine("Start with: cat brief.txt   Then: objectives, help. Type exit to leave.");
        while (true)
        {
            Console.Write($"operator@kivu-gw:{op.WorkingDirectory}$ ");
            var input = Console.ReadLine();
            if (input is null || input.Trim() == "exit") break;
            if (input.Trim().Length == 0) continue;
            Console.WriteLine(op.Execute(input).Output);
            if (op.Completed && input.StartsWith("submit", StringComparison.Ordinal))
                Console.WriteLine(op.Execute("report").Output);
        }
    }
}
