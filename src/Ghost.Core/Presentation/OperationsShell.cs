using Ghost.Core.Missions;
using Ghost.Core.Terminal;

namespace Ghost.Core.Presentation;

/// <summary>Finite interpreter for the current fictional mandate. Never invokes a host shell, filesystem or network.</summary>
public static class OperationsShell
{
    public static TerminalResult Execute(GenesisCampaign campaign, string missionId, string? input)
    {
        if (campaign.Missions().All(m => m.Mandate.Id != missionId || m.Phase != MissionPhase.Active))
            return Fail(TerminalStatus.PermissionDenied, "No active mandate.");
        if (string.IsNullOrWhiteSpace(input) || input.Length > VirtualTerminal.MaxInputLength || input.Any(char.IsControl))
            return Fail(TerminalStatus.InvalidInput, "Invalid input.");
        var args = input.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var command = args[0];
        if (args.Length == 1)
        {
            if (command == "whoami") return Ok("operator");
            if (command == "pwd") return Ok(VirtualTerminal.WorkingDirectory);
            if (command == "help")
                return Ok(missionId switch
                {
                    "GEN-01" => "whoami\npwd\nls\ncat <file>\nhelp",
                    "GEN-02" => "whoami\npwd\nhosts\nservices <host-id>\nobserve <service-id>\nevents\nobservations\nclock\nadvance\nhelp",
                    _ => "whoami\npwd\nls\ncat <artifact-id>\nhelp"
                });
        }
        if (missionId == "GEN-01") return campaign.ExecuteFirstTerminal(input);
        if (missionId == "GEN-02")
        {
            if (args.Length == 1)
            {
                switch (command)
                {
                    case "hosts":
                        return Ok(Lines(campaign.Inventory().Select(h => $"{h.Id} | {h.Name} | {h.VirtualAddress}")));
                    case "events":
                        return Ok(Lines(campaign.Events().Select(e => $"{e.Id} | T{e.Tick:D4} | {e.Summary}")));
                    case "observations":
                        return Ok(Lines(campaign.Observations().Select(o => $"{o.Id} | T{o.Tick:D4} | {o.Service.Name} | {o.Service.State}")));
                    case "clock":
                        return Ok($"T{campaign.AtlasState().Tick:D4}");
                    case "advance":
                        return From(campaign.Apply(new(missionId, CampaignActionKind.Advance)));
                }
            }
            if (args.Length == 2 && command == "services")
            {
                if (!campaign.Inventory().Any(h => h.Id == args[1]))
                    return Fail(TerminalStatus.NotFound, "Authorized host not found.");
                return Ok(Lines(campaign.ServicesFor(args[1]).Select(s => $"{s.Id} | {s.Name} | {s.State}")));
            }
            if (args.Length == 2 && command == "observe")
                return From(campaign.Apply(new(missionId, CampaignActionKind.ObserveService, Target: args[1])));
        }
        else if (missionId is "GEN-03" or "GEN-04" or "GEN-05")
        {
            if (args.Length == 1 && command == "ls")
                return Ok(Lines(campaign.Artifacts(missionId).Select(a => $"{a.Id} | {a.Title}")));
            if (args.Length == 2 && command == "cat")
                return From(campaign.Apply(new(missionId, CampaignActionKind.InspectArtifact, Target: args[1])));
        }
        return Fail(TerminalStatus.UnsupportedCommand, "Command not supported. Type help.");
    }

    private static string Lines(IEnumerable<string> rows)
    {
        var output = string.Join("\n", rows);
        return output.Length == 0 ? "(no entries)" : output;
    }

    private static TerminalResult From(CampaignResult result) => result.Success
        ? Ok(result.Message) : Fail(TerminalStatus.PermissionDenied, result.Message);
    private static TerminalResult Ok(string output) => new(TerminalStatus.Success, output);
    private static TerminalResult Fail(TerminalStatus status, string output) => new(status, output);
}
