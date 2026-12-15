using Ghost.Core.Missions;

namespace Ghost.Core.Intelligence;

public sealed record CareerSkill(string Id, string Name, int Level, int Passed, int BestScore);
public sealed record CareerTrack(string Id, string Name, int Foundations, int Required, bool FutureTraining);
public sealed record CareerView(string Rank, int Experience, int Reputation, IReadOnlyList<CareerSkill> Skills, IReadOnlyList<CareerTrack> Tracks);

/// <summary>In-game progression only. Tracks show foundation readiness, not professional mastery or new permissions.</summary>
public static class CareerEngine
{
    public static CareerView Build(GenesisCampaign campaign, bool french = true)
    {
        string L(string fr, string en) => french ? fr : en;
        var names = new[] { L("Preuves et rédaction", "Evidence and reporting"), L("Observation réseau", "Network observation"),
            L("Corrélation d'événements", "Event correlation"), L("Analyse des accès", "Access policy analysis"), L("Réponse aux incidents", "Incident reasoning") };
        var skills = campaign.Knowledge().Select((s, i) => new CareerSkill(s.MissionId, names[i],
            s.HighestPassedDifficulty is { } d ? (int)d + 1 : 0, s.Passed, s.BestScore)).ToArray();
        CareerTrack Track(string id, string name, params string[] required) =>
            new(id, name, skills.Count(s => required.Contains(s.Id) && s.Level > 0), required.Length, true);
        var tracks = new[]
        {
            Track("red", "Red Team Operator", "GEN-01", "GEN-02", "GEN-04"),
            Track("blue", "Blue Team Analyst", "GEN-02", "GEN-03", "GEN-05"),
            Track("dfir", "Digital Forensics", "GEN-01", "GEN-03", "GEN-05"),
            Track("dev", "Cyber Tool Developer", "GEN-01", "GEN-02"),
            Track("intel", "Intelligence Analyst", "GEN-01", "GEN-03", "GEN-05"),
            Track("ai", "AI Security Engineer", "GEN-01", "GEN-04", "GEN-05")
        };
        var profile = campaign.Profile();
        return new(profile.Rank, profile.Experience, campaign.Contracts().Count(c => c.Completed) * 25,
            Array.AsReadOnly(skills), Array.AsReadOnly(tracks));
    }
}
