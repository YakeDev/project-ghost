using Ghost.Core.Operations;

namespace Ghost.Core.Station;

/// <summary>How much the game accompanies the operator. Chosen at first launch, changeable at any time.</summary>
public enum GuidanceLevel
{
    /// <summary>Step by step: Echo shows one command at a time and explains it when it is needed.</summary>
    Recrue,
    /// <summary>Questions only, hints in three tiers (reminder, lead, demonstration) that cost points.</summary>
    Operateur,
    /// <summary>No hints. Echo only explains commands. The only level that counts toward mastery.</summary>
    Expert
}

public static class Guidance
{
    public static OperationMode ToMode(this GuidanceLevel level) =>
        level == GuidanceLevel.Expert ? OperationMode.Expert : OperationMode.Guided;

    public static string Label(this GuidanceLevel level) => level switch
    {
        GuidanceLevel.Recrue => "Recrue",
        GuidanceLevel.Operateur => "Opérateur",
        _ => "Expert"
    };

    public static string Description(this GuidanceLevel level) => level switch
    {
        GuidanceLevel.Recrue => "Pas à pas : Echo te montre une commande à la fois et t'explique pourquoi.",
        GuidanceLevel.Operateur => "Les questions seules. Des indices en trois paliers si tu bloques (ils coûtent des points).",
        _ => "Aucun indice. Echo explique les commandes, pas l'enquête. Seul niveau qui mène à la maîtrise."
    };
}

public enum MissionSide { Defense, Attaque }

/// <summary>The six stages every mission goes through, so the operator always knows where they are.</summary>
public enum MissionStage { Alerte, Contrat, Enquete, Action, Rapport, Debrief }

public static class Stages
{
    public static readonly MissionStage[] All = Enum.GetValues<MissionStage>();

    public static string Label(this MissionStage stage, MissionSide side) => (stage, side) switch
    {
        (MissionStage.Alerte, MissionSide.Defense) => "Alerte",
        (MissionStage.Alerte, _) => "Demande",
        (MissionStage.Contrat, _) => "Contrat",
        (MissionStage.Enquete, MissionSide.Defense) => "Enquête",
        (MissionStage.Enquete, _) => "Reconnaissance",
        (MissionStage.Action, MissionSide.Defense) => "Confinement",
        (MissionStage.Action, _) => "Exploitation",
        (MissionStage.Rapport, _) => "Rapport",
        _ => "Débrief"
    };
}

/// <summary>The alert (defense) or request (attack) that opens a mission.</summary>
public sealed record MissionAlert(string Severity, string Title, string Source, string Time, string Detail);

/// <summary>One guided step for the Recrue level. Done when a successful command contains every token.</summary>
public sealed record TutorialStep(string Instruction, string Example, string Explanation, IReadOnlyList<string> Tokens)
{
    public bool Matches(string command) =>
        Tokens.All(t => command.Contains(t, StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// An action on the simulated world (block an address, disable an account...). The engine checks the target
/// against the generated facts; a known wrong target is refused with an explanation.
/// </summary>
public sealed record MissionAction(
    string Id,
    string Verb,
    string Label,
    string Help,
    string Expected,
    bool CaseSensitive,
    IReadOnlyDictionary<string, string> KnownWrong,
    string EffectLine,
    string Success)
{
    /// <summary>The adversary's reaction: this action only appears once that action is applied.</summary>
    public string? RevealedBy { get; init; }
    /// <summary>Live log line of the threat this action stops, while it is visible and not applied.</summary>
    public string? Threat { get; init; }
    /// <summary>What a teammate says when this action triggers a reaction.</summary>
    public string? Reaction { get; init; }
    /// <summary>Hint shown in the empty target field.</summary>
    public string Placeholder { get; init; } = "cible";
    /// <summary>Text of the button that applies the action.</summary>
    public string Button { get; init; } = "Exécuter";
}

/// <summary>The alert's activity chart: lines of <see cref="File"/> containing <see cref="Keyword"/>, counted per slot.</summary>
public sealed record AlertChartSpec(string File, string Keyword, string Unit, int StartHour, int SlotMinutes, string Caption);

public sealed record ReportChoice(string Id, string Text, bool Correct, string Explanation);

public enum TimelineActor { Attaquant, Defense, Systeme }

public sealed record TimelineEntry(string Time, string Text, TimelineActor Actor);

public sealed record StoryMessage(string From, string Text, MissionStage Stage);

public enum SkillLevel { Inconnue, Decouverte, Pratiquee, Maitrisee }

public sealed record SkillDefinition(string Id, string Name, string Tactic, MissionSide Side);

/// <summary>
/// One step of an incident reconstruction (the Miroir): what happened, the traces it left in the logs,
/// the ATT&amp;CK technique, and how a defender spots it. Fictional, built from the mission's generated logs.
/// </summary>
public sealed record ReplayStep(
    string Time,
    string Title,
    string Narrative,
    string Technique,
    IReadOnlyList<string> Traces,
    string Detection,
    TimelineActor Actor);

/// <summary>A phase of the attacker's progress, reached after <see cref="AtSecond"/> seconds of mission time.</summary>
public sealed record KillChainPhase(string Id, string Label, int AtSecond, string Damage);

/// <summary>Everything a mission needs, generated from a seed. Pure data: the engine is <see cref="MissionRun"/>.</summary>
public sealed record MissionBlueprint(
    string Id,
    string Code,
    string Title,
    MissionSide Side,
    OperationScenario Scenario,
    MissionAlert Alert,
    string Client,
    string Contract,
    IReadOnlyList<string> Scope,
    IReadOnlyList<TutorialStep> Tutorial,
    IReadOnlyList<MissionAction> Actions,
    string ThreatLine,
    IReadOnlyList<ReportChoice> Recommendations,
    IReadOnlyList<ReportChoice> Techniques,
    IReadOnlyList<TimelineEntry> Timeline,
    IReadOnlyList<string> ExpertCommands,
    IReadOnlyList<StoryMessage> Story,
    IReadOnlyList<SkillDefinition> Skills,
    IReadOnlyList<string> Resources,
    string NextHook)
{
    /// <summary>Attacker progress for the incident clock (empty: no clock).</summary>
    public IReadOnlyList<KillChainPhase> KillChain { get; init; } = Array.Empty<KillChainPhase>();

    /// <summary>Attack side: commands outside the written scope end the mission (empty on defense).</summary>
    public IReadOnlyList<string> OutOfScope { get; init; } = Array.Empty<string>();

    /// <summary>Attack side: noise added per verb; the opposing SOC closes access at 100.</summary>
    public IReadOnlyDictionary<string, int> Noise { get; init; } = new Dictionary<string, int>(StringComparer.Ordinal);

    /// <summary>The incident reconstructed step by step for the Miroir (empty: no reconstruction).</summary>
    public IReadOnlyList<ReplayStep> Reconstruction { get; init; } = Array.Empty<ReplayStep>();

    /// <summary>Hidden detail a careful operator can pin to the investigation board (NULL's signature).</summary>
    public string? Anomaly { get; init; }

    /// <summary>The alert screen's chart (null: no chart).</summary>
    public AlertChartSpec? Chart { get; init; }

    /// <summary>Low-priority alerts shown under the real one, for realism.</summary>
    public IReadOnlyList<(string Level, string Title)> QuietAlerts { get; init; } = Array.Empty<(string, string)>();

    /// <summary>Clock of the first live log line, in seconds after midnight.</summary>
    public int LiveStart { get; init; } = 3 * 3600;

    /// <summary>Title of the actions panel (which tools the operator controls).</summary>
    public string ActionsTitle { get; init; } = "Pare-feu et annuaire";
}

/// <summary>A mission type the game can generate.</summary>
public interface IMissionDefinition
{
    string Id { get; }
    string Code { get; }
    string Title { get; }
    MissionSide Side { get; }
    string Summary { get; }
    /// <summary>Missions that must be completed before this one is offered.</summary>
    IReadOnlyList<string> Requires { get; }
    MissionBlueprint Build(ulong seed);
}
