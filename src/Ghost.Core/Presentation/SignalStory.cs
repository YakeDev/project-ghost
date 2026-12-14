using Ghost.Core.Missions;

namespace Ghost.Core.Presentation;

public sealed record StoryDossier(string MissionId, string Title, bool Available, bool Completed, string? Hook);

/// <summary>Localized story projection over the existing journal. No new checkpoint actions or unlock rules.</summary>
public static class SignalStory
{
    public static IReadOnlyList<StoryDossier> Dossiers(GenesisCampaign campaign, bool french = true) =>
        Array.AsReadOnly(campaign.Missions().Select(m => new StoryDossier(
            m.Mandate.Id, m.Unlocked ? m.Mandate.Title : (french ? "Dossier classifié" : "Classified dossier"),
            m.Unlocked, m.Experience > 0, m.Unlocked ? SignalExperience.Hook(m.Mandate.Id, french) : null)).ToArray());

    public static IReadOnlyList<CampaignMessage> Messages(GenesisCampaign campaign, bool french = true) =>
        Array.AsReadOnly(campaign.Inbox().Select(m => Localize(m, french)).ToArray());

    public static CampaignMessage? Debrief(GenesisCampaign campaign, string missionId, bool french = true) =>
        Messages(campaign, french).FirstOrDefault(m => m.Id == missionId + "-debrief");

    public static string ChoiceLabel(NarrativeChoice choice, bool french = true) => !french ? choice.Label : choice.Id switch
    {
        "reliability" => "Prioriser la continuité des services",
        "documentation" => "Prioriser les preuves et la préparation aux incidents",
        _ => choice.Label
    };

    private static CampaignMessage Localize(CampaignMessage message, bool french)
    {
        string L(string fr, string en) => french ? fr : en;
        if (message.Id.EndsWith("-brief", StringComparison.Ordinal))
        {
            var title = message.Id switch
            {
                "GEN-01-brief" => L("Premier contact", "First contact"),
                "GEN-02-brief" => L("Un nouveau mandat", "A new mandate"),
                "GEN-03-brief" => L("Dossier d'archives", "Archive dossier"),
                "GEN-04-brief" => L("Une question d'accès", "A question of access"),
                "GEN-05-brief" => L("Signal prioritaire", "Priority signal"),
                _ => message.Subject
            };
            return message with { Subject = title, Body = SignalExperience.Transmission(message.Id[..6], french) };
        }
        var body = message.Id switch
        {
            "GEN-01-debrief" => L("Ton rapport est accepté. Ton autorisation d'opérateur est élargie. Mira prépare le dossier partenaire : nous devons maintenant observer les services concernés avant de tirer une conclusion.", "Your report has been accepted. Your operator authorization has expanded. Mira is preparing the partner dossier: we must now observe the relevant services before drawing a conclusion."),
            "GEN-02-debrief" => L("Tes observations sont enregistrées. Nous avons maintenant une chronologie à confronter aux documents. Sam a obtenu un accès limité aux archives du partenaire.", "Your observations are recorded. We now have a timeline to compare with the records. Sam has obtained limited access to the partner's archives."),
            "GEN-03-debrief" => L("Le dossier documentaire est transmis. L'équipe peut maintenant examiner une anomalie d'accès. Reste prudent : les éléments réunis ne suffisent pas à désigner un responsable.", "The documentary review has been submitted. The team can now examine an access discrepancy. Remain cautious: the collected evidence does not establish who is responsible."),
            "GEN-04-debrief" => L("Ton analyse des permissions est enregistrée. Echo souhaite que tu examines un dernier signal avant notre réunion de synthèse. Il te transmettra le mandat autorisé.", "Your permissions review has been recorded. Echo wants you to review one final signal before our summary meeting. The authorized mandate will be sent to you."),
            "GEN-05-debrief" => L("Les cinq mandats sont validés. Le dossier initial est clôturé, mais l'affaire reste ouverte. Choisis avec l'équipe la priorité du suivi. Nous conserverons tes observations.", "All five mandates are validated. The initial dossier is closed, but the wider case remains open. Choose the follow-up priority with the team. Your observations will be retained."),
            "GEN-05-followup" => L("Nous pouvons consacrer le suivi à la continuité des services ou à la qualité des preuves. Les deux priorités sont légitimes. Ta décision est conservée, sans modifier ta note.", "We can focus the follow-up on service continuity or evidence quality. Both priorities are valid. Your decision is retained without altering your score."),
            "GEN-05-decision" => french ? (message.Sender == "Mira" ? "Priorité enregistrée : continuité et résilience des services." : "Priorité enregistrée : documentation, transmission et préparation des preuves.") : message.Body,
            _ => message.Body
        };
        var subject = message.Id.EndsWith("-debrief", StringComparison.Ordinal) ? L("Transmission de clôture", "Closing transmission")
            : message.Id.EndsWith("-followup", StringComparison.Ordinal) ? L("Priorité du suivi", "Follow-up priority")
            : message.Id.EndsWith("-decision", StringComparison.Ordinal) ? L("Décision enregistrée", "Decision recorded") : message.Subject;
        return message with { Body = body, Subject = subject };
    }
}
