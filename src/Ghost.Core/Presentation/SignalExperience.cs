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

    public static string Transmission(string missionId, bool french) => (missionId, french) switch
    {
        ("GEN-01", true) => "ECHO — Bienvenue, opérateur.\n\nIl y a quelques jours, l’un de nos analystes a découvert une anomalie dans les systèmes d’une organisation partenaire.\n\nPeu après, certaines informations ont cessé d’être accessibles.\n\nNous ignorons encore s’il s’agit d’un incident technique ou de quelque chose de beaucoup plus important.\n\nAvant de te donner accès au dossier, nous devons évaluer tes capacités.\n\nÀ partir de maintenant, observe tout. Ne suppose rien.",
        ("GEN-01", false) => "ECHO — Welcome, operator.\n\nA few days ago, one of our analysts discovered an anomaly in a partner organization’s systems.\n\nShortly afterwards, some information became inaccessible.\n\nWe still do not know whether this is a technical incident or something much more significant.\n\nBefore granting you access to the case, we must assess your capabilities.\n\nFrom now on, observe everything. Assume nothing.",
        ("GEN-02", true) => "MIRA — L'équipe de Kivu Systems a remarqué une variation de service. Observe les ressources autorisées dans le temps. Nous avons besoin de faits, pas d'une accusation prématurée.",
        ("GEN-02", false) => "MIRA — Kivu Systems has noticed a service change. Observe the authorized resources over time. We need facts, not a premature accusation.",
        ("GEN-03", true) => "SAM — Les documents ne racontent pas tous la même histoire. Compare les traces disponibles et établis une chronologie défendable avant de transmettre ta conclusion.",
        ("GEN-03", false) => "SAM — The records do not all tell the same story. Compare the available evidence and establish a defensible timeline before reporting.",
        ("GEN-04", true) => "MIRA — Nous devons clarifier une anomalie d'accès. Compare ce que montrent les documents avec ce qui est autorisé. Préserve le périmètre du mandat.",
        ("GEN-04", false) => "MIRA — We need to clarify an access discrepancy. Compare the records with the authorized policy. Preserve the mandate's scope.",
        ("GEN-05", true) => "ECHO — Une alerte est arrivée, mais une alerte n'est pas une preuve suffisante. Assemble les éléments disponibles et recommande une réponse proportionnée.",
        ("GEN-05", false) => "ECHO — An alert has arrived, but an alert is not sufficient evidence. Assemble the available records and recommend a proportionate response.",
        _ => ""
    };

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
