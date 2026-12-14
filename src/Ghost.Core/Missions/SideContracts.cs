namespace Ghost.Core.Missions;

public sealed record ContractSource(string Id, string Title, string Content);
public sealed record ContractOption(string Id, string Label);
public sealed record ContractView(string Id, string Title, string Brief, string Prerequisite, bool Available,
    bool Completed, IReadOnlyList<ContractSource> Sources, IReadOnlyList<string> Inspected,
    IReadOnlyList<ContractOption> Options);

/// <summary>Independent fictional casework. Rewards never affect main campaign XP or permissions.</summary>
internal static class SideContracts
{
    private sealed record Definition(string Id, string Title, string Brief, string Prerequisite,
        ContractSource[] Sources, ContractOption[] Options, string Resolution);
    private static readonly Definition[] Definitions =
    {
        new("CTR-01", "Archive handover", "Sam requests a short review of an isolated archive handover.",
            "GEN-01", new[]
            {
                new ContractSource("manifest", "Handover manifest", "Expected: two verified documents; delivered: one verified document."),
                new ContractSource("receipt", "Receipt", "One document is marked pending verification.")
            }, new[]
            {
                new ContractOption("hold", "Hold closure and request verification of the pending item"),
                new ContractOption("close", "Mark the handover complete")
            }, "hold"),
        new("CTR-02", "Service continuity", "Mira requests an independent review of a fictional service handover.",
            "GEN-02", new[]
            {
                new ContractSource("status", "Service status", "Service restored; verification pending."),
                new ContractSource("policy", "Continuity procedure", "Closure requires documented verification after restoration.")
            }, new[]
            {
                new ContractOption("verify", "Request documented verification before closing"),
                new ContractOption("close", "Close the ticket without verification")
            }, "verify")
    };

    internal static IReadOnlyList<ContractView> Build(IReadOnlyList<CampaignMissionView> missions, IReadOnlyList<CampaignAction> journal)
    {
        var idle = missions.All(m => m.Phase != MissionPhase.Active);
        return Array.AsReadOnly(Definitions.Select(d =>
        {
            var eligible = missions.Any(m => m.Mandate.Id == d.Prerequisite && m.Experience > 0);
            var completed = journal.Any(a => a.Kind == CampaignActionKind.ResolveContract && a.Target == d.Id + ":" + d.Resolution);
            var inspected = d.Sources.Where(s => journal.Any(a => a.Kind == CampaignActionKind.InspectContract &&
                a.Target == d.Id + ":" + s.Id)).Select(s => s.Id).ToArray();
            return new ContractView(d.Id, eligible ? d.Title : "Classified contract",
                eligible ? d.Brief : "", d.Prerequisite, idle && eligible && !completed, completed,
                eligible ? Array.AsReadOnly(d.Sources.ToArray()) : Array.Empty<ContractSource>(),
                Array.AsReadOnly(inspected),
                eligible ? Array.AsReadOnly(d.Options.ToArray()) : Array.Empty<ContractOption>());
        }).ToArray());
    }

    internal static CampaignResult Validate(CampaignAction action, IReadOnlyList<CampaignMissionView> missions,
        IReadOnlyList<CampaignAction> journal)
    {
        var target = action.Target ?? "";
        var parts = target.Split(':');
        if (parts.Length != 2) return new(false, "Invalid contract reference.");
        var definition = Definitions.FirstOrDefault(d => d.Id == parts[0] && d.Prerequisite == action.MissionId);
        if (definition is null) return new(false, "Contract unavailable.");
        var view = Build(missions, journal).Single(c => c.Id == definition.Id);
        if (!view.Available) return new(false, "Contract unavailable during an operation or after completion.");
        if (action.Kind == CampaignActionKind.InspectContract)
        {
            if (!view.Sources.Any(s => s.Id == parts[1]) || view.Inspected.Contains(parts[1]))
                return new(false, "Source unavailable or already inspected.");
            return new(true, "Contract source inspected.");
        }
        if (view.Inspected.Count != definition.Sources.Length)
            return new(false, "Review the authorized sources first.");
        if (parts[1] != definition.Resolution)
            return new(false, "Resolution does not satisfy the documented requirements. Review your evidence.");
        return new(true, "Contract completed. Reputation +25.");
    }
}
