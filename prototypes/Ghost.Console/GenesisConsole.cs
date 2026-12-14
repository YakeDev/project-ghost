using Ghost.Core.Missions;

namespace Ghost.ConsolePrototype;

internal static class GenesisConsole
{
    public static void Run()
    {
        var mission = new MissionTimeline();
        var atlas = new NetworkAtlasSession();
        var store = new GenesisStore(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "GHOST", "GenesisConsole"));
        var briefing = FirstContactSession.Briefing;
        Console.WriteLine($"GHOST / {briefing.Id} — {briefing.Title}");
        Console.WriteLine("SIMULATION ONLY / OFFLINE / experimental console");
        Console.WriteLine(briefing.Scope);
        Console.WriteLine(briefing.Brief);
        while (true)
        {
            var state = mission.Snapshot();
            Console.WriteLine($"\n{state.Phase} | Attempt {state.Attempt} | XP {state.Experience} | Best {state.BestScore}");
            Console.WriteLine("1 Accept  2 Terminal  3 Files  4 Journal  5 Report  6 Debrief  7 Hint  8 Replay  9 Events  10 Save  11 Load  12 Network Atlas  0 Exit");
            Console.Write("Select: ");
            var selection = Console.ReadLine();
            switch (selection)
            {
                case null: case "0": return;
                case "1":
                    Console.Write("Difficulty (1 Guided / 2 Standard / 3 Expert): ");
                    var difficulty = Console.ReadLine() switch
                    {
                        "1" => Difficulty.Guided, "2" => Difficulty.Standard,
                        "3" => Difficulty.Expert, _ => (Difficulty)(-1)
                    };
                    Show(mission.Accept(difficulty)); break;
                case "2":
                    Console.Write("operator@ghost:~$ ");
                    var result = mission.Execute(Console.ReadLine());
                    Console.WriteLine(result.Output); break;
                case "3":
                    Console.WriteLine("Virtual files: brief.txt, notes.txt");
                    Console.Write("Filename: ");
                    Console.WriteLine(mission.InspectDocument(Console.ReadLine()).Output); break;
                case "4":
                    foreach (var e in state.Evidence)
                        Console.WriteLine($"{e.Id} | {e.SourceId} | {e.Observation}");
                    Console.WriteLine("Consulted sources: " + string.Join(", ", state.ConsultedSources));
                    Console.Write("Source ID (blank to return): ");
                    var source = Console.ReadLine();
                    if (string.IsNullOrWhiteSpace(source)) break;
                    Console.Write("Observation: ");
                    Show(mission.RecordEvidence(source, Console.ReadLine())); break;
                case "5":
                    if (state.Phase != MissionPhase.Active) { Console.WriteLine("No active mandate."); break; }
                    Console.Write("Finding (1 Training workspace / 2 External system): ");
                    var finding = Console.ReadLine() switch
                    {
                        "1" => Finding.TrainingWorkspace, "2" => Finding.ExternalSystem, _ => Finding.Unspecified
                    };
                    Console.Write("Evidence ID: ");
                    var evidence = Console.ReadLine();
                    Console.Write("Hypothesis: ");
                    var hypothesis = Console.ReadLine();
                    Console.Write("Confidence (1 Low / 2 Medium / 3 High): ");
                    var confidence = Console.ReadLine() switch
                    {
                        "1" => Confidence.Low, "2" => Confidence.Medium,
                        "3" => Confidence.High, _ => (Confidence)(-1)
                    };
                    Console.Write("Recommendation (1 Document within scope / 2 Expand beyond mandate): ");
                    var recommendation = Console.ReadLine() switch
                    {
                        "1" => Recommendation.DocumentWithinScope, "2" => Recommendation.ExpandBeyondMandate,
                        _ => Recommendation.Unspecified
                    };
                    Show(mission.Submit(new(finding, evidence, hypothesis, confidence, recommendation)));
                    break;
                case "6":
                    if (state.Assessment is not { } score) { Console.WriteLine("No assessment yet."); break; }
                    Console.WriteLine($"Score {score.Score}/100 | Objectives {score.Objectives}/50 | Evidence {score.Evidence}/30 | Report {score.Report}/20");
                    Console.WriteLine(score.Feedback); break;
                case "7": Console.WriteLine(mission.RequestHint() ?? "No hint available."); break;
                case "8":
                    if (atlas.Snapshot().Phase == MissionPhase.Active)
                        Console.WriteLine("Finish the active Atlas mandate first.");
                    else Show(mission.Replay());
                    break;
                case "9":
                    foreach (var entry in mission.Events())
                        Console.WriteLine($"T{entry.Tick:D4} | Attempt {entry.Attempt} | {entry.Summary}");
                    break;
                case "10":
                    Console.Write("Replace local checkpoint? (y/N): ");
                    if (Console.ReadLine() == "y")
                    {
                        store.TrySave(mission, out var saved);
                        Console.WriteLine(saved);
                    }
                    break;
                case "11":
                    Console.Write("Replace GEN-01 session and discard any in-memory GEN-02 progress? (y/N): ");
                    if (Console.ReadLine() == "y")
                    {
                        if (store.TryLoad(out var restored, out var loaded) && restored is not null)
                        {
                            mission = restored;
                            atlas = new NetworkAtlasSession();
                        }
                        Console.WriteLine(loaded);
                    }
                    break;
                case "12":
                    if (state.Phase != MissionPhase.Completed)
                        Console.WriteLine("Network Atlas is locked until First Contact is complete.");
                    else
                    {
                        Console.WriteLine("GEN-02 is experimental; its progress is in memory only.");
                        AtlasConsole.Run(atlas);
                    }
                    break;
                default: Console.WriteLine("Unknown menu option."); break;
            }
        }
    }
    private static void Show(MissionResult result) => Console.WriteLine(result.Message);
}
