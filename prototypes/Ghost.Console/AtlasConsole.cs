using Ghost.Core.Missions;
using Ghost.Core.World;

namespace Ghost.ConsolePrototype;

internal static class AtlasConsole
{
    public static void Run(NetworkAtlasSession mission)
    {
        Console.WriteLine($"GHOST / {NetworkAtlasSession.Briefing.Title}");
        Console.WriteLine(NetworkAtlasSession.Briefing.Scope);
        Console.WriteLine(NetworkAtlasSession.Briefing.Brief);
        while (true)
        {
            var snapshot = mission.Snapshot();
            Console.WriteLine($"\n{snapshot.Phase} | Tick {snapshot.Tick} | XP {snapshot.Experience}");
            Console.WriteLine("1 Accept  2 Inventory  3 Services  4 Observe  5 Advance  6 Events  7 Evidence  8 Report  9 Hint  10 Replay  0 Return");
            switch (Console.ReadLine())
            {
                case null: case "0": return;
                case "1":
                    Console.Write("Difficulty (1 Guided / 2 Standard / 3 Expert): ");
                    var difficulty = Console.ReadLine() switch
                    {
                        "1" => Difficulty.Guided, "2" => Difficulty.Standard,
                        "3" => Difficulty.Expert, _ => (Difficulty)(-1)
                    };
                    Console.WriteLine(mission.Accept(difficulty).Message); break;
                case "2":
                    foreach (var host in mission.Inventory())
                        Console.WriteLine($"{host.Id} | {host.Name} | {host.Role} | {host.VirtualAddress}");
                    foreach (var link in mission.Topology()) Console.WriteLine($"{link.From} <-> {link.To}");
                    break;
                case "3":
                    Console.Write("Virtual host ID: ");
                    foreach (var service in mission.ServicesFor(Console.ReadLine()))
                        Console.WriteLine($"{service.Id} | {service.Name} | {service.State}");
                    break;
                case "4":
                    Console.Write("Virtual service ID: ");
                    var observed = mission.ObserveService(Console.ReadLine());
                    Console.WriteLine(observed is null ? "Observation unavailable." :
                        $"{observed.Id} | T{observed.Tick:D4} | {observed.Service.Name} | {observed.Service.State}");
                    break;
                case "5":
                    Console.WriteLine(mission.Advance() ? "Logical time advanced." : "No further time advance available.");
                    break;
                case "6":
                    foreach (var entry in mission.Events())
                        Console.WriteLine($"{entry.Id} | T{entry.Tick:D4} | {entry.ServiceId} | {entry.Summary}");
                    break;
                case "7":
                    foreach (var item in mission.Observations())
                        Console.WriteLine($"{item.Id} | T{item.Tick:D4} | {item.Service.Id} | {item.Service.State}");
                    break;
                case "8":
                    if (snapshot.Phase != MissionPhase.Active) { Console.WriteLine("No active mandate."); break; }
                    Console.Write("First observation ID: "); var first = Console.ReadLine();
                    Console.Write("Second observation ID: "); var second = Console.ReadLine();
                    Console.Write("Event ID: "); var entryId = Console.ReadLine();
                    Console.Write("Observed state (1 Available / 2 Degraded / 3 Offline): ");
                    var state = Console.ReadLine() switch
                    {
                        "1" => ServiceState.Available, "2" => ServiceState.Degraded,
                        "3" => ServiceState.Offline, _ => (ServiceState)(-1)
                    };
                    Console.Write("Report note: "); var note = Console.ReadLine();
                    Console.WriteLine(mission.Submit(new(first, second, entryId, state, note)).Message);
                    if (mission.Snapshot().Assessment is { } assessment)
                        Console.WriteLine($"Score {assessment.Score}/100 | {assessment.Feedback}");
                    break;
                case "9": Console.WriteLine(mission.RequestHint() ?? "No hint available."); break;
                case "10": Console.WriteLine(mission.Replay().Message); break;
                default: Console.WriteLine("Unknown menu option."); break;
            }
        }
    }
}
