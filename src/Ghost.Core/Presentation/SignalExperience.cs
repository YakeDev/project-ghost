namespace Ghost.Core.Presentation;

public enum SignalStage { Headquarters, Operations, Workstation }

/// <summary>Presentation routing only: never grants authorization or modifies the campaign.</summary>
public static class SignalExperience
{
    public static SignalStage StageFor(string view) => view switch
    {
        "Workspace" or "Debrief" => SignalStage.Operations,
        "Terminal" or "Files" or "Network Atlas" or "Event Viewer" or "Evidence Journal" or "Report Desk" or "Echo Mentor" or "Inbox" => SignalStage.Workstation,
        _ => SignalStage.Headquarters
    };

    public static string PrimaryTool(string missionId) => missionId switch
    {
        "GEN-01" => "Terminal", "GEN-02" => "Network Atlas", _ => "Files"
    };

    public static IReadOnlyList<string> ToolsFor(string missionId)
    {
        var tools = new List<string> { "Workspace" };
        if (missionId == "GEN-01") tools.AddRange(new[] { "Terminal", "Files" });
        else if (missionId == "GEN-02") tools.AddRange(new[] { "Network Atlas", "Event Viewer" });
        else tools.Add("Files");
        tools.AddRange(new[] { "Evidence Journal", "Report Desk", "Inbox", "Echo Mentor" });
        return Array.AsReadOnly(tools.ToArray());
    }

    public static string Hook(string missionId, bool french) => (missionId, french) switch
    {
        ("GEN-01", true) => "Une session inconnue. Ton premier mandat.",
        ("GEN-01", false) => "An unfamiliar session. Your first mandate.",
        ("GEN-02", true) => "Un service change d'état. Que s'est-il passé ?",
        ("GEN-02", false) => "A service changes state. What happened?",
        ("GEN-03", true) => "Des traces à confronter. Une histoire à reconstruire.",
        ("GEN-03", false) => "Records to compare. A story to reconstruct.",
        ("GEN-04", true) => "Des droits à examiner. Une décision à justifier.",
        ("GEN-04", false) => "Access to review. A decision to justify.",
        ("GEN-05", true) => "Un signal inexpliqué. Des faits à établir.",
        ("GEN-05", false) => "An unexplained signal. Facts to establish.",
        (_, true) => "Choisis une opération.",
        _ => "Choose an operation."
    };
}
