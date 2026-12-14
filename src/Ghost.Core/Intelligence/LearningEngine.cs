using Ghost.Core.Missions;

namespace Ghost.Core.Intelligence;

public sealed record PracticeResult(string MissionId, Difficulty Difficulty, Assessment Assessment);
public sealed record SkillProgress(string MissionId, string Skill, int Submissions, int Passed,
    int BestScore, Difficulty? HighestPassedDifficulty);
public sealed record MissionRecommendation(string? MissionId, Difficulty? SuggestedDifficulty, string Reason);
public sealed record MentorBrief(string Title, string Message, string? NextTool);

/// <summary>Read-only pedagogical projections from validated in-game outcomes.
/// Not an estimate of real-world competence; no model, network or external actions.</summary>
public static class LearningEngine
{
    private static readonly (string Id, string Skill)[] Skills =
    {
        ("GEN-01", "Evidence and reporting"), ("GEN-02", "Network observation"),
        ("GEN-03", "Event correlation"), ("GEN-04", "Access policy analysis"),
        ("GEN-05", "Incident reasoning")
    };

    public static IReadOnlyList<SkillProgress> Knowledge(IReadOnlyList<PracticeResult> results)
    {
        return Array.AsReadOnly(Skills.Select(skill =>
        {
            var attempts = results.Where(r => r.MissionId == skill.Id).ToArray();
            var passed = attempts.Where(r => r.Assessment.Passed).ToArray();
            return new SkillProgress(skill.Id, skill.Skill, attempts.Length, passed.Length,
                attempts.Length == 0 ? 0 : attempts.Max(r => r.Assessment.Score),
                passed.Length == 0 ? null : (Difficulty?)passed.Max(r => (int)r.Difficulty));
        }).ToArray());
    }

    public static MissionRecommendation Recommend(IReadOnlyList<CampaignMissionView> missions,
        IReadOnlyList<PracticeResult> results)
    {
        var active = missions.FirstOrDefault(m => m.Phase == MissionPhase.Active);
        if (active is not null) return new(active.Mandate.Id, null, "Resume your active mandate; its difficulty is unchanged.");
        var next = missions.FirstOrDefault(m => m.Unlocked && m.Experience == 0);
        if (next is not null)
        {
            var previous = results.LastOrDefault(r => r.Assessment.Passed);
            var suggested = previous is null || previous.Difficulty == Difficulty.Guided
                ? Difficulty.Guided : Difficulty.Standard;
            // Repeated failed submissions on the preceding case suggest more scaffolding.
            if (previous is not null && results.Count(r => r.MissionId == previous.MissionId && !r.Assessment.Passed) >= 2)
                suggested = Difficulty.Guided;
            return new(next.Mandate.Id, suggested, "Continue the available curriculum. Difficulty is a suggestion, not a requirement.");
        }
        var skills = Knowledge(results);
        var practice = skills.FirstOrDefault(s => s.HighestPassedDifficulty is Difficulty.Guided or Difficulty.Standard);
        if (practice is not null)
            return new(practice.MissionId, null, "Review a completed mandate. Replay retains the original difficulty in this version.");
        return new(null, null, "Genesis is complete. Review your evidence and follow-up plan.");
    }

    public static MentorBrief Coach(CampaignMissionView? mission, Difficulty? difficulty,
        Assessment? assessment)
    {
        if (mission is null || !mission.Unlocked)
            return new("Mandate unavailable", "Select an unlocked mandate from the Mission Board.", "Mission Board");
        if (mission.Phase == MissionPhase.Available)
            return new("Prepare the mandate", "Read the authorized scope and choose your preferred difficulty.", "Workspace");
        if (mission.Phase == MissionPhase.Completed)
            return new("Reflect on the investigation", "Review the assessment and explain how your evidence supported your conclusion.", "Debrief");
        if (difficulty == Difficulty.Expert)
            return new("Expert mode", "Operational coaching is disabled during this active attempt.", null);
        if (assessment is { Passed: false })
        {
            // Discuss categories only, without revealing correct references, choices or schedules.
            if (assessment.Objectives < 50)
                return new("Review the objective", "Check which parts of the authorized mandate you have actually investigated.", "Workspace");
            if (assessment.Evidence < 30)
                return new("Strengthen the evidence", "Revisit the sources and verify that the report refers to observations you collected.", "Evidence Journal");
            return new("Review your reasoning", "Separate observations from conclusions and reconsider whether your recommendation follows from the evidence.", "Report Desk");
        }
        return difficulty == Difficulty.Guided
            ? new("Use a structured workflow", "Read the mandate, inspect authorized resources, organize your observations and prepare your report.", "Workspace")
            : new("Work independently", "Keep your reasoning grounded in the mandate and preserve evidence before drawing conclusions.", null);
    }
}
