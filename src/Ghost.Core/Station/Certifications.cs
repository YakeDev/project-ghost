using System.Globalization;
using System.Text;

namespace Ghost.Core.Station;

/// <summary>One condition of a certification, with a label the player can read and act on.</summary>
public sealed record CertRequirement(string Label, Func<OperatorProfile, bool> Met);

/// <summary>
/// An internal GHOST certification (defense side). Earned once all requirements are met, kept forever,
/// with the date it was earned. Nothing here is a real-world certificate.
/// </summary>
public sealed record Certification(string Id, string Code, string Name, string Summary, IReadOnlyList<CertRequirement> Requirements)
{
    public bool Eligible(OperatorProfile profile) => Requirements.All(r => r.Met(profile));
    public int MetCount(OperatorProfile profile) => Requirements.Count(r => r.Met(profile));
}

public static class Certifications
{
    public const int WatchThreshold = 1000;
    public const int BoardThreshold = 4;

    private static CertRequirement Mission(string id, string title) => new($"Réussir {id} · {title}", p => p.Completed(id));

    private static readonly string[] Prerequisites = { "cert.triage", "cert.investigation", "cert.response", "cert.hunt" };

    private static int AtLeast(OperatorProfile p, SkillLevel level) => p.Skills.Values.Count(s => s.Level >= level);

    public static readonly IReadOnlyList<Certification> All = new[]
    {
        new Certification("cert.triage", "GHOST-T1", "Analyste de triage",
            "Trier une alerte vite et bien : vrai incident ou faux positif, preuves à l'appui.",
            new[]
            {
                Mission("OP-01", "Night Shift"),
                Mission("OP-02", "Hameçon"),
                new CertRequirement($"Garde de nuit : {WatchThreshold} points en une garde", p => p.NightWatchBest >= WatchThreshold)
            }),
        new Certification("cert.investigation", "GHOST-I2", "Analyste d'investigation",
            "Lire des journaux variés, corréler, et transformer ce qu'on a vu en règle de détection.",
            new[]
            {
                Mission("OP-03", "Vitrine"),
                Mission("OP-04", "Pont"),
                new CertRequirement("Garder au moins une règle de détection active", p => p.Rules.Count > 0),
                new CertRequirement("Deux compétences au moins « pratiquées »", p => AtLeast(p, SkillLevel.Pratiquee) >= 2)
            }),
        new Certification("cert.response", "GHOST-R3", "Réponse à incident",
            "Confiner sans casser : privilèges, mouvement latéral, fuite de données, et des décisions assumées.",
            new[]
            {
                Mission("OP-05", "Racine"),
                Mission("OP-06", "Domaine"),
                Mission("OP-07", "Fuite"),
                new CertRequirement("Trancher trois dilemmes", p => p.Choices.Count >= 3)
            }),
        new Certification("cert.hunt", "GHOST-H4", "Chasseur de menaces",
            "Chercher sans alerte : partir d'une hypothèse et la prouver dans les journaux.",
            new[]
            {
                new CertRequirement("Terminer une chasse (trois hypothèses prouvées)", p => p.HuntBest > 0),
                new CertRequirement($"Épingler {BoardThreshold} indices au tableau d'enquête", p => NullBoard.Found(p).Count >= BoardThreshold)
            }),
        new Certification("cert.operator", "GHOST-O5", "Opérateur confirmé",
            "La synthèse : l'examen réussi avec la mention A ou S, et une vraie maîtrise.",
            new[]
            {
                new CertRequirement("Réussir OP-08 · Examen avec A ou S",
                    p => p.Missions.TryGetValue("OP-08", out var m) && m.Completions > 0 && m.BestGrade is "A" or "S"),
                new CertRequirement("Trois compétences « maîtrisées » (Expert, sans indice, deux graines)", p => AtLeast(p, SkillLevel.Maitrisee) >= 3),
                new CertRequirement("Obtenir les quatre autres certifications",
                    p => Prerequisites.All(p.Certificates.ContainsKey))
            })
    };

    public static bool Has(OperatorProfile profile, string id) => profile.Certificates.ContainsKey(id);

    /// <summary>Awards every certification whose requirements are now met. Earned ones are never taken back.</summary>
    public static IReadOnlyList<Certification> Award(OperatorProfile profile, DateTime today)
    {
        var earned = new List<Certification>();
        // Twice: the last one depends on the others, which can be earned in the same pass.
        for (var pass = 0; pass < 2; pass++)
            foreach (var cert in All)
                if (!Has(profile, cert.Id) && cert.Eligible(profile))
                {
                    profile.Certificates[cert.Id] = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    earned.Add(cert);
                }
        return earned;
    }
}

/// <summary>A summary of the operator, shown on the card screen and exportable as plain text.</summary>
public sealed record OperatorCard(
    string Callsign, string Matricule, string Grade, int Missions, int MissionsTotal, int Mastered, int Practiced,
    int WatchBest, int HuntBest, int Clues, int CluesTotal, string Standing, IReadOnlyList<(Certification Cert, string Date)> Certificates)
{
    public const string DefaultCallsign = "OPÉRATEUR";
    public const int MaxCallsign = 20;

    public static OperatorCard Build(OperatorProfile profile)
    {
        var callsign = string.IsNullOrWhiteSpace(profile.Callsign) ? DefaultCallsign : profile.Callsign;
        var reputation = Dilemmas.Reputation(profile).ToArray();
        var standing = reputation.Length == 0 || reputation.All(r => r.Value == 0)
            ? "Aucune décision encore"
            : string.Join(" · ", reputation.OrderByDescending(r => r.Value).Take(1).Select(r => $"Confiance : {Dilemmas.Name(r.Key)}"));
        return new OperatorCard(callsign, Badge(callsign), profile.Grade,
            MissionCatalog.All.Count(d => profile.Completed(d.Id)), MissionCatalog.All.Count,
            profile.Skills.Values.Count(s => s.Level == SkillLevel.Maitrisee),
            profile.Skills.Values.Count(s => s.Level >= SkillLevel.Pratiquee),
            profile.NightWatchBest, profile.HuntBest, NullBoard.Found(profile).Count, NullBoard.Clues.Count, standing,
            Certifications.All.Where(c => profile.Certificates.ContainsKey(c.Id)).Select(c => (c, profile.Certificates[c.Id])).ToArray());
    }

    /// <summary>Keeps letters, digits, dash and underscore; upper case; at most <see cref="MaxCallsign"/> characters.</summary>
    public static string CleanCallsign(string? value)
    {
        var kept = new string((value ?? "").Trim().Where(c => char.IsLetterOrDigit(c) || c is '-' or '_').Take(MaxCallsign).ToArray());
        return kept.ToUpperInvariant();
    }

    /// <summary>A stable badge number derived from the callsign (FNV-1a), e.g. GH-3F2A-91C0.</summary>
    public static string Badge(string callsign)
    {
        var hash = 2166136261u;
        foreach (var b in Encoding.UTF8.GetBytes(callsign)) { hash ^= b; hash *= 16777619u; }
        return $"GH-{hash >> 16:X4}-{hash & 0xFFFF:X4}";
    }

    public string ToText()
    {
        var text = new StringBuilder();
        text.AppendLine("GHOST · CARTE D'OPÉRATEUR");
        text.AppendLine($"{Callsign} · {Matricule} · grade {Grade}");
        text.AppendLine($"Missions réussies : {Missions}/{MissionsTotal}");
        text.AppendLine($"Compétences : {Mastered} maîtrisée(s), {Practiced} pratiquée(s) ou plus");
        text.AppendLine($"Garde de nuit : record {WatchBest} · Chasse : record {HuntBest}");
        text.AppendLine($"Tableau d'enquête : {Clues}/{CluesTotal} indices · {Standing}");
        text.AppendLine(Certificates.Count == 0 ? "Certifications : aucune pour l'instant" : "Certifications :");
        foreach (var (cert, date) in Certificates) text.AppendLine($"  {cert.Code} {cert.Name} · {date}");
        text.Append("Certifications internes au jeu GHOST, sans valeur officielle.");
        return text.ToString();
    }
}
