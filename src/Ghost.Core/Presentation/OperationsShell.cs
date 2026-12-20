using Ghost.Core.Missions;
using Ghost.Core.Shell;
using Ghost.Core.Terminal;

namespace Ghost.Core.Presentation;

/// <summary>
/// Simulated shell for the current fictional mandate. Mission verbs are combined with the standard
/// text filters (grep, sort, uniq, wc, head, tail, cut) through pipes, for example
/// <c>events | grep Degraded | wc -l</c>. Never invokes a host shell, file system or network.
/// </summary>
public static class OperationsShell
{
    private const string Filters = "Filters: grep, head, tail, sort, uniq, wc, cut. Combine with |, e.g. events | grep T0003";

    public static TerminalResult Execute(GenesisCampaign campaign, string missionId, string? input)
    {
        if (campaign.Missions().All(m => m.Mandate.Id != missionId || m.Phase != MissionPhase.Active))
            return Fail(TerminalStatus.PermissionDenied, "No active mandate.");
        if (!ShellParser.TryParse(input, out var line, out var error))
            return Fail(TerminalStatus.InvalidInput, error);

        // A single GEN-01 document command keeps its provenance id for the evidence journal.
        var first = line.Stages[0];
        if (missionId == "GEN-01" && line.Stages.Count == 1 && first[0] is "ls" or "cat")
            return campaign.ExecuteFirstTerminal(string.Join(' ', first));

        var shell = new CommandShell(null, MissionCommands(campaign, missionId).Concat(TextCommands.All));
        var result = shell.Execute(line);
        return new(ToTerminal(result.Status), result.Output);
    }

    private static IEnumerable<IShellCommand> MissionCommands(GenesisCampaign campaign, string missionId)
    {
        var verbs = new List<IShellCommand>
        {
            Verb("whoami", "whoami", 0, _ => ShellResult.Ok("operator")),
            Verb("pwd", "pwd", 0, _ => ShellResult.Ok(VirtualTerminal.WorkingDirectory))
        };
        switch (missionId)
        {
            case "GEN-01":
                verbs.Add(Verb("ls", "ls", 0, _ => FromTerminal(campaign.ExecuteFirstTerminal("ls"))));
                verbs.Add(Verb("cat", "cat <file>", 1, a => FromTerminal(campaign.ExecuteFirstTerminal("cat " + a[0]))));
                break;
            case "GEN-02":
                verbs.Add(Verb("hosts", "hosts", 0, _ => Ok(Lines(campaign.Inventory()
                    .Select(h => $"{h.Id} | {h.Name} | {h.VirtualAddress}")))));
                verbs.Add(Verb("services", "services <host-id>", 1, a =>
                    !campaign.Inventory().Any(h => h.Id == a[0])
                        ? ShellResult.Fail(ShellStatus.NotFound, "Authorized host not found.")
                        : Ok(Lines(campaign.ServicesFor(a[0]).Select(s => $"{s.Id} | {s.Name} | {s.State}")))));
                verbs.Add(Verb("observe", "observe <service-id>", 1, a =>
                    From(campaign.Apply(new(missionId, CampaignActionKind.ObserveService, Target: a[0])))));
                verbs.Add(Verb("events", "events", 0, _ => Ok(Lines(campaign.Events()
                    .Select(e => $"{e.Id} | T{e.Tick:D4} | {e.Summary}")))));
                verbs.Add(Verb("observations", "observations", 0, _ => Ok(Lines(campaign.Observations()
                    .Select(o => $"{o.Id} | T{o.Tick:D4} | {o.Service.Name} | {o.Service.State}")))));
                verbs.Add(Verb("clock", "clock", 0, _ => ShellResult.Ok($"T{campaign.AtlasState().Tick:D4}")));
                verbs.Add(Verb("advance", "advance", 0, _ => From(campaign.Apply(new(missionId, CampaignActionKind.Advance)))));
                break;
            case "GEN-03" or "GEN-04" or "GEN-05":
                verbs.Add(Verb("ls", "ls", 0, _ => Ok(Lines(campaign.Artifacts(missionId).Select(a => $"{a.Id} | {a.Title}")))));
                verbs.Add(Verb("cat", "cat <artifact-id>", 1, a =>
                    From(campaign.Apply(new(missionId, CampaignActionKind.InspectArtifact, Target: a[0])))));
                break;
        }
        var usage = string.Join("\n", verbs.Select(v => v.Usage).Append("help"));
        verbs.Add(new DelegateCommand("help", "help", _ => ShellResult.Ok(usage + "\n" + Filters)));
        return verbs;
    }

    /// <summary>A mission verb with a fixed argument count. Mission verbs start a pipeline; they ignore piped input.</summary>
    private static IShellCommand Verb(string name, string usage, int arguments, Func<IReadOnlyList<string>, ShellResult> run) =>
        new DelegateCommand(name, usage, invocation => invocation.Arguments.Count == arguments
            ? run(invocation.Arguments)
            : ShellResult.Fail(ShellStatus.InvalidArguments, "usage: " + usage));

    private static string Lines(IEnumerable<string> rows)
    {
        var output = string.Join("\n", rows);
        return output.Length == 0 ? "(no entries)" : output;
    }

    private static ShellResult Ok(string output) => ShellResult.Ok(output);

    private static ShellResult From(CampaignResult result) => result.Success
        ? ShellResult.Ok(result.Message) : ShellResult.Fail(ShellStatus.PermissionDenied, result.Message);

    private static ShellResult FromTerminal(TerminalResult result) => new(result.Status switch
    {
        TerminalStatus.Success => ShellStatus.Success,
        TerminalStatus.NotFound => ShellStatus.NotFound,
        TerminalStatus.PermissionDenied => ShellStatus.PermissionDenied,
        TerminalStatus.InvalidArguments => ShellStatus.InvalidArguments,
        TerminalStatus.UnsupportedCommand => ShellStatus.UnsupportedCommand,
        _ => ShellStatus.InvalidInput
    }, result.Output);

    private static TerminalStatus ToTerminal(ShellStatus status) => status switch
    {
        ShellStatus.Success => TerminalStatus.Success,
        ShellStatus.UnsupportedCommand => TerminalStatus.UnsupportedCommand,
        ShellStatus.InvalidArguments => TerminalStatus.InvalidArguments,
        ShellStatus.PermissionDenied => TerminalStatus.PermissionDenied,
        ShellStatus.NotFound or ShellStatus.NotDirectory or ShellStatus.IsDirectory => TerminalStatus.NotFound,
        _ => TerminalStatus.InvalidInput
    };

    private static TerminalResult Fail(TerminalStatus status, string output) => new(status, output);
}
