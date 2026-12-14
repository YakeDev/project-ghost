using Ghost.Core.Missions;

namespace Ghost.Core.Presentation;

public sealed record MissionStep(string Title, string Detail, string Tool, bool Done);
public sealed record MissionGuide(string Context, string Goal, IReadOnlyList<MissionStep> Steps, bool Detailed)
{
    public MissionStep? Next => Steps.FirstOrDefault(s => !s.Done);
}

/// <summary>Presentation-only guidance derived from current campaign state. No grading changes.</summary>
public static class MissionOnboarding
{
    public static MissionGuide Build(GenesisCampaign campaign, string missionId, bool french = true)
    {
        string L(string fr, string en) => french ? fr : en;
        var mission = campaign.Missions().FirstOrDefault(m => m.Mandate.Id == missionId);
        if (mission is null || !mission.Unlocked)
            return new(L("Mandat verrouillé.", "Mandate locked."), "", Array.Empty<MissionStep>(), false);
        var active = mission.Phase == MissionPhase.Active;
        var completed = mission.Phase == MissionPhase.Completed;
        var difficulty = missionId switch
        {
            "GEN-01" => campaign.FirstState().Difficulty,
            "GEN-02" => campaign.AtlasState().Difficulty,
            _ => campaign.InvestigationState(missionId)!.Difficulty
        };
        var context = missionId switch
        {
            "GEN-01" => L("Tu viens de rejoindre GHOST. Echo te confie un exercice d'orientation sur un poste de travail fictif.",
                "You have just joined GHOST. Echo has assigned an orientation exercise on a fictional workstation."),
            "GEN-02" => L("Kivu Systems te confie l'observation de ses services informatiques fictifs.", "Kivu Systems has assigned a review of its fictional services."),
            "GEN-03" => L("L'équipe te confie des journaux et des documents de maintenance fictifs.", "The team has assigned fictional logs and maintenance records."),
            "GEN-04" => L("L'équipe souhaite comprendre une anomalie de droits d'accès dans un environnement fictif.", "The team needs to understand a fictional access discrepancy."),
            _ => L("Une alerte fictive nécessite une investigation et un rapport prudent.", "A fictional alert requires investigation and a careful report.")
        };
        var goal = missionId switch
        {
            "GEN-01" => L("Identifier la nature de ton environnement, recueillir une preuve et expliquer tes conclusions dans un rapport.", "Identify the nature of your environment, collect evidence and explain your findings in a report."),
            "GEN-02" => L("Comparer des observations de services dans le temps et les relier à un événement.", "Compare service observations over time and correlate them with an event."),
            "GEN-03" => L("Comparer les documents pour expliquer un événement sans supposer sa cause.", "Compare records to explain an event without assuming its cause."),
            "GEN-04" => L("Comparer les droits observés avec la politique autorisée et proposer une réponse limitée.", "Compare observed access with authorized policy and propose a limited response."),
            _ => L("Déterminer ce que les preuves établissent et proposer une réponse adaptée.", "Determine what the evidence establishes and recommend an appropriate response.")
        };
        var steps = new List<MissionStep>();
        void Add(string title, string detail, string tool, bool done) =>
            steps.Add(new(title, detail, tool, completed || done));
        if (!active && !completed)
        {
            Add(L("Accepter le mandat", "Accept the mandate"), L("Lis le briefing et choisis la difficulté.", "Read the briefing and select difficulty."), "Workspace", false);
            return new(context, goal, Array.AsReadOnly(steps.ToArray()), true);
        }
        if (active && difficulty == Difficulty.Expert)
            return new(context, goal, Array.Empty<MissionStep>(), false);
        if (active && difficulty == Difficulty.Standard)
            return new(context, goal, Array.Empty<MissionStep>(), false);
        if (missionId == "GEN-01")
        {
            var state = campaign.FirstState();
            Add(L("Lire le briefing", "Read the briefing"), L("Ouvre la messagerie et marque le message d'Echo comme lu.", "Open the inbox and mark Echo's message read."), "Inbox",
                campaign.Inbox().Any(m => m.Id == "GEN-01-brief" && m.Read));
            Add(L("Explorer les documents", "Explore documents"), L("Dans le terminal, essaie help, pwd et ls. Lis un document avec cat suivi du nom du fichier, ou ouvre Fichiers.", "Try help, pwd and ls in the terminal. Read a document with cat followed by its filename, or open Files."), "Terminal", state.ConsultedSources.Count > 0);
            Add(L("Enregistrer une observation", "Record an observation"), L("Dans Journal, sélectionne une source consultée. Note un fait observable et enregistre-le pour obtenir une référence de preuve.", "In Journal, select a consulted source. Record an observable fact to obtain an evidence reference."), "Evidence Journal", state.Evidence.Count > 0);
        }
        else if (missionId == "GEN-02")
        {
            Add(L("Observer les services", "Observe services"), L("Ouvre Réseau. Enregistre des observations à différents instants en avançant l'horloge logique.", "Open Network. Record observations at different times by advancing the logical clock."), "Network Atlas",
                campaign.Observations().Select(o => o.Tick).Distinct().Count() >= 2);
            Add(L("Consulter les événements", "Review events"), L("Compare les observations avec le journal d'événements. Les références sont visibles dans les outils.", "Compare observations with the event log. References appear in the tools."), "Event Viewer", campaign.Events().Count > 0);
        }
        else
        {
            var state = campaign.InvestigationState(missionId)!;
            Add(L("Examiner les documents", "Examine records"), L("Dans Fichiers, consulte plusieurs sources et compare leurs informations.", "In Files, inspect several sources and compare their information."), "Files", state.Inspected.Count >= 2);
        }
        Add(L("Rédiger et soumettre le rapport", "Write and submit the report"), L("Choisis une conclusion, rattache tes preuves, explique ton raisonnement et soumets le rapport.", "Select a conclusion, reference evidence, explain your reasoning and submit."), "Report Desk", false);
        return new(context, goal, Array.AsReadOnly(steps.ToArray()), true);
    }
}
