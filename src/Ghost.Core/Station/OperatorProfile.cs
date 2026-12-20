using System.Text.Json;
using System.Text.Json.Serialization;

namespace Ghost.Core.Station;

public sealed class SkillRecord
{
    public SkillLevel Level { get; set; }
    /// <summary>Distinct seeds won in Expert without hints. Two make the skill mastered.</summary>
    public List<ulong> ExpertSeeds { get; set; } = new();
}

public sealed class MissionRecord
{
    public int Runs { get; set; }
    public int Completions { get; set; }
    public int BestScore { get; set; }
    public string BestGrade { get; set; } = "";
    /// <summary>Seed of the last finished run, to reconstruct that exact night in the Miroir (0: none).</summary>
    public ulong LastSeed { get; set; }
}

public sealed class StationSettings
{
    public double Volume { get; set; } = 0.7;
    public bool Muted { get; set; }
    public bool Ambience { get; set; } = true;
    public int FontSize { get; set; } = 16;
    public bool ReducedMotion { get; set; }
    /// <summary>Keyboard layout chosen at installation (shown in the settings; the simulation does not remap keys).</summary>
    public string Keyboard { get; set; } = "AZERTY (France)";
    /// <summary>Minutes without input before the desktop locks; 0 never locks.</summary>
    public int LockAfterMinutes { get; set; } = 10;
    /// <summary>Desktop ambience (see SystemProgress.Ambiences).</summary>
    public string Wallpaper { get; set; } = "Nuit";
    /// <summary>Desktop background image (see SystemProgress.Backgrounds).</summary>
    public string Background { get; set; } = "lubumbashi";
    /// <summary>Interface sound theme (see SystemProgress.SoundThemes).</summary>
    public string SoundTheme { get; set; } = "Classique";
}

/// <summary>
/// The operator's local profile: level of guidance, skills, missions, settings and the mission in progress.
/// Saved automatically; there is no save or load button.
/// </summary>
public sealed class OperatorProfile
{
    public const int CurrentVersion = 1;
    public const int MaxBytes = 512 * 1024;
    private const int MaxEntries = 256;

    public int Version { get; set; } = CurrentVersion;
    public bool Onboarded { get; set; }
    public GuidanceLevel Guidance { get; set; } = GuidanceLevel.Recrue;
    public Dictionary<string, SkillRecord> Skills { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, MissionRecord> Missions { get; set; } = new(StringComparer.Ordinal);
    public MissionCheckpoint? Active { get; set; }
    public StationSettings Settings { get; set; } = new();
    /// <summary>Anomalies pinned to the investigation board, by mission id.</summary>
    public List<string> Board { get; set; } = new();
    /// <summary>Detection rules written by the operator (pattern lines).</summary>
    public List<DetectionRule> Rules { get; set; } = new();
    /// <summary>Standing with factions, changed by moral choices.</summary>
    public Dictionary<string, int> Reputation { get; set; } = new(StringComparer.Ordinal);
    /// <summary>Choices already made, by choice id.</summary>
    public Dictionary<string, string> Choices { get; set; } = new(StringComparer.Ordinal);
    public int NightWatchBest { get; set; }
    public int HuntBest { get; set; }
    /// <summary>Internal certifications earned, by id, with the date (yyyy-MM-dd).</summary>
    public Dictionary<string, string> Certificates { get; set; } = new(StringComparer.Ordinal);
    /// <summary>Name shown on the operator card (letters, digits, - and _).</summary>
    public string Callsign { get; set; } = "";
    /// <summary>The station's notepad, kept between sessions.</summary>
    public string Notes { get; set; } = "";
    public const int MaxNotes = 32 * 1024;
    /// <summary>Installed GHOST/OS version (updates arrive with closed cases).</summary>
    public string OsVersion { get; set; } = SystemProgress.BaseVersion;
    /// <summary>Achievement id to the date it was earned.</summary>
    public Dictionary<string, string> Achievements { get; set; } = new(StringComparer.Ordinal);
    /// <summary>Things found on the operator's own machine (secret achievements).</summary>
    public List<string> Discoveries { get; set; } = new();
    /// <summary>Last night (NullFinale): 0 not started, 1 in progress, 2 closed; and the steps done.</summary>
    public int FinaleStage { get; set; }
    /// <summary>Course library: lessons opened, and lessons whose quiz was answered without a mistake.</summary>
    public List<string> Lessons { get; set; } = new();
    public List<string> LessonsMastered { get; set; } = new();
    public List<string> FinaleFound { get; set; } = new();

    public bool Completed(string missionId) => Missions.TryGetValue(missionId, out var m) && m.Completions > 0;

    public SkillLevel Skill(string id) => Skills.TryGetValue(id, out var s) ? s.Level : SkillLevel.Inconnue;

    /// <summary>Career grade from mastered work, following the canon: Recrue, then Opérateur after the exam.</summary>
    public string Grade => Completed("OP-08") ? "Opérateur" : "Recrue";

    /// <summary>Records a finished mission: best score, then each skill's level from how it was played.</summary>
    public IReadOnlyList<(SkillDefinition Skill, SkillLevel Before, SkillLevel After)> Record(MissionBlueprint blueprint, MissionOutcome outcome)
    {
        var record = Missions.TryGetValue(blueprint.Id, out var existing) ? existing : Missions[blueprint.Id] = new MissionRecord();
        record.Runs++;
        record.LastSeed = outcome.Seed;
        var success = outcome.Grade != "ÉCHEC";
        if (success) record.Completions++;
        if (outcome.Total > record.BestScore) { record.BestScore = outcome.Total; record.BestGrade = outcome.Grade; }
        Active = null;

        var changes = new List<(SkillDefinition, SkillLevel, SkillLevel)>();
        if (outcome.AnomalyPinned && !Board.Contains(blueprint.Id)) Board.Add(blueprint.Id);
        if (Dilemmas.For(blueprint.Id) is { } dilemma && dilemma.Options.Any(o => o.Id == outcome.Decision))
        {
            Choices[dilemma.Id] = outcome.Decision!;
            Reputation = Dilemmas.Reputation(this).ToDictionary(p => p.Key.ToString(), p => p.Value, StringComparer.Ordinal);
        }
        if (!success) return changes;
        foreach (var skill in blueprint.Skills)
        {
            var s = Skills.TryGetValue(skill.Id, out var current) ? current : Skills[skill.Id] = new SkillRecord();
            var before = s.Level;
            var earned = outcome.Guidance switch
            {
                GuidanceLevel.Recrue => SkillLevel.Decouverte,
                GuidanceLevel.Operateur => outcome.HintsUsed <= 1 ? SkillLevel.Pratiquee : SkillLevel.Decouverte,
                _ => outcome.HintsUsed == 0 ? SkillLevel.Pratiquee : SkillLevel.Decouverte
            };
            if (outcome.Guidance == GuidanceLevel.Expert && outcome.HintsUsed == 0 && !s.ExpertSeeds.Contains(outcome.Seed) && s.ExpertSeeds.Count < 16)
                s.ExpertSeeds.Add(outcome.Seed);
            if (s.ExpertSeeds.Count >= 2) earned = SkillLevel.Maitrisee;
            if (earned > s.Level) s.Level = earned;
            changes.Add((skill, before, s.Level));
        }
        return changes;
    }

    // ---------- persistence ----------

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        MaxDepth = 16
    };

    public string Serialize() => JsonSerializer.Serialize(this, Options);

    /// <summary>Reads a profile; anything malformed or out of bounds gives a fresh profile instead of a crash.</summary>
    public static OperatorProfile Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || json.Length > MaxBytes) return new OperatorProfile();
        try
        {
            var profile = JsonSerializer.Deserialize<OperatorProfile>(json, Options);
            return profile is null ? new OperatorProfile() : profile.Sanitized();
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or ArgumentException or InvalidOperationException)
        {
            return new OperatorProfile();
        }
    }

    private OperatorProfile Sanitized()
    {
        if (Version != CurrentVersion || !Enum.IsDefined(Guidance)) return new OperatorProfile();
        Skills = new Dictionary<string, SkillRecord>((Skills ?? new()).Where(p => p.Key is { Length: <= 64 } && p.Value is not null &&
            Enum.IsDefined(p.Value.Level)).Take(MaxEntries), StringComparer.Ordinal);
        foreach (var s in Skills.Values) s.ExpertSeeds = (s.ExpertSeeds ?? new()).Distinct().Take(16).ToList();
        Missions = new Dictionary<string, MissionRecord>((Missions ?? new()).Where(p => p.Key is { Length: <= 32 } && p.Value is not null)
            .Take(MaxEntries), StringComparer.Ordinal);
        Settings ??= new StationSettings();
        Settings.Volume = double.IsFinite(Settings.Volume) ? Math.Clamp(Settings.Volume, 0, 1) : 0.7;
        Settings.FontSize = Math.Clamp(Settings.FontSize, 14, 24);
        Settings.Keyboard = Settings.Keyboard is { Length: > 0 and <= 40 } ? Settings.Keyboard : "AZERTY (France)";
        Settings.LockAfterMinutes = Math.Clamp(Settings.LockAfterMinutes, 0, 120);
        Board = (Board ?? new()).Where(b => b is { Length: <= 32 }).Distinct().Take(MaxEntries).ToList();
        Rules = (Rules ?? new()).Where(r => r is not null && DetectionRule.IsValid(r)).Take(32).ToList();
        Reputation = new Dictionary<string, int>((Reputation ?? new()).Where(p => p.Key is { Length: <= 32 })
            .Take(16).Select(p => KeyValuePair.Create(p.Key, Math.Clamp(p.Value, -100, 100))), StringComparer.Ordinal);
        Choices = new Dictionary<string, string>((Choices ?? new()).Where(p => p.Key is { Length: <= 32 } && p.Value is { Length: <= 32 })
            .Take(MaxEntries), StringComparer.Ordinal);
        NightWatchBest = Math.Max(0, NightWatchBest);
        HuntBest = Math.Max(0, HuntBest);
        Certificates = new Dictionary<string, string>((Certificates ?? new()).Where(p => p.Key is { Length: <= 32 } && p.Value is { Length: <= 10 })
            .Take(32), StringComparer.Ordinal);
        Callsign = OperatorCard.CleanCallsign(Callsign);
        OsVersion = System.Version.TryParse(OsVersion, out var os) && os.Major is >= 4 and <= 9 ? OsVersion! : SystemProgress.BaseVersion;
        Achievements = new Dictionary<string, string>((Achievements ?? new()).Where(p => p.Key is { Length: <= 32 } && p.Value is { Length: <= 10 })
            .Take(64), StringComparer.Ordinal);
        FinaleStage = Math.Clamp(FinaleStage, 0, 2);
        Lessons = (Lessons ?? new()).Where(d => d is { Length: <= 32 }).Distinct().Take(128).ToList();
        LessonsMastered = (LessonsMastered ?? new()).Where(d => d is { Length: <= 32 }).Distinct().Take(128).ToList();
        FinaleFound = (FinaleFound ?? new()).Where(d => d is { Length: <= 16 }).Distinct().Take(8).ToList();
        Discoveries = (Discoveries ?? new()).Where(d => d is { Length: <= 32 }).Distinct().Take(32).ToList();
        Settings.Wallpaper = Settings.Wallpaper is { Length: > 0 and <= 20 } ? Settings.Wallpaper : "Nuit";
        Settings.Background = SystemProgress.Backgrounds.Any(b => b.Id == Settings.Background) ? Settings.Background! : "lubumbashi";
        Settings.SoundTheme = SystemProgress.SoundThemes.Any(t => t.Name == Settings.SoundTheme) ? Settings.SoundTheme! : "Classique";
        Notes = (Notes ?? "").Length > MaxNotes ? Notes![..MaxNotes] : Notes ?? "";
        if (Active is not null && !MissionRun.TryRestore(Active, out _)) Active = null;
        return this;
    }
}
