namespace Ghost.Core.Missions;

public sealed record CampaignMessage(string Id, string Sender, string Subject, string Body, bool Read);
public sealed record OperatorProfile(string Rank, int Experience, int CompletedMandates, int TotalMandates,
    string AuthorizationTier, string? FollowUpPriority);
public sealed record NarrativeChoice(string Id, string Label);
public sealed record OrganizationBrief(string Name, string Sector, string Description);

/// <summary>Deterministic story projection. No external messaging or generated executable content.</summary>
internal static class GenesisNarrative
{
    internal static readonly OrganizationBrief Organization = new("Kivu Systems", "Fictional enterprise services",
        "A regional organization maintaining a document archive and monitoring infrastructure. GHOST receives limited investigative mandates.");
    private sealed record Chapter(string MissionId, string Sender, string Subject, string Brief, string FollowUp);
    private static readonly Chapter[] Chapters =
    {
        new("GEN-01", "Echo", "A new operator", "Welcome to GHOST. Your first mandate is an orientation in our authorized workspace. Take your time; precision matters more than speed.",
            "Your first mandate is recorded. The team can now assign a broader investigation."),
        new("GEN-02", "Mira", "A changing picture", "Kivu Systems has authorized a review of selected virtual services. Keep observations tied to their source and logical time.",
            "Your network review has been accepted. The operations desk is preparing the next set of records."),
        new("GEN-03", "Sam", "The records are ready", "The archive team has released a limited set of fictional records. Distinguish what the records establish from what you merely suspect.",
            "The archive review is recorded. The team has authorized an access-policy investigation."),
        new("GEN-04", "Mira", "A question of access", "We have received a fictional access discrepancy. Work within the approved mandate and preserve the relevant documentation.",
            "Your access review is recorded. A new incident investigation is available."),
        new("GEN-05", "Echo", "An uncertain signal", "An incident requires a careful review. Communicate what you can substantiate and preserve the limits of your knowledge.",
            "The Genesis campaign is complete. Your record is retained for future operations.")
    };

    internal static IReadOnlyList<NarrativeChoice> Choices { get; } = Array.AsReadOnly(new[]
    {
        new NarrativeChoice("reliability", "Prioritize service reliability in the follow-up"),
        new NarrativeChoice("documentation", "Prioritize documentation and incident readiness")
    });

    internal static IReadOnlyList<CampaignMessage> Inbox(IReadOnlyList<CampaignMissionView> missions,
        IReadOnlyList<CampaignAction> journal)
    {
        var read = journal.Where(a => a.Kind == CampaignActionKind.ReadMessage)
            .Select(a => a.Target).ToHashSet(StringComparer.Ordinal);
        var items = new List<CampaignMessage>();
        void Add(string id, string sender, string subject, string body) =>
            items.Add(new(id, sender, subject, body, read.Contains(id)));
        foreach (var chapter in Chapters)
        {
            var mission = missions.Single(m => m.Mandate.Id == chapter.MissionId);
            if (mission.Unlocked)
                Add(chapter.MissionId + "-brief", chapter.Sender, chapter.Subject, chapter.Brief);
            if (mission.Experience > 0)
                Add(chapter.MissionId + "-debrief", "Mira", "Mandate acknowledged", chapter.FollowUp);
        }
        if (missions.All(m => m.Experience > 0))
        {
            Add("GEN-05-followup", "Sam", "Choose a follow-up priority",
                "Both service reliability and documentation are valid priorities. Record your preference for the team's follow-up plan. This does not affect your score.");
            var choice = journal.LastOrDefault(a => a.Kind == CampaignActionKind.NarrativeDecision)?.Target;
            if (choice == "reliability")
                Add("GEN-05-decision", "Mira", "Reliability follow-up recorded",
                    "Your preference is recorded. The next planning brief will emphasize continuity and service resilience.");
            else if (choice == "documentation")
                Add("GEN-05-decision", "Sam", "Documentation follow-up recorded",
                    "Your preference is recorded. The next planning brief will emphasize handover and evidence readiness.");
        }
        return Array.AsReadOnly(items.ToArray());
    }

    internal static OperatorProfile Profile(IReadOnlyList<CampaignMissionView> missions,
        IReadOnlyList<CampaignAction> journal)
    {
        int complete = missions.Count(m => m.Experience > 0);
        string rank = complete switch { 0 => "Recruit", 1 => "Junior Operator", 2 or 3 => "Operator",
            4 => "Investigator", _ => "Genesis Graduate" };
        string scope = complete switch { 0 => "Orientation", 1 => "Scoped inventory",
            2 or 3 => "Evidence review", 4 => "Incident review", _ => "Genesis complete" };
        return new(rank, missions.Sum(m => m.Experience), complete, missions.Count, scope,
            journal.LastOrDefault(a => a.Kind == CampaignActionKind.NarrativeDecision)?.Target);
    }
}
