using Ghost.Core.World;

namespace Ghost.ConsolePrototype;

internal static class WorldConsole
{
    public static void Run()
    {
        var world = new DynamicWorldSession();
        var terminal = world.Terminal;
        Console.WriteLine("GHOST / Virtual World Laboratory v0.2");
        Console.WriteLine("SIMULATION / OFFLINE / fictional resources only");
        Console.WriteLine("Type help for virtual commands. :inventory, :services, :topology, :advance, :events, :pause, :resume, :exit for preview controls.");
        while (true)
        {
            Console.Write($"[T{world.Tick:D4}] operator@ghost:{terminal.WorkingDirectory}$ ");
            var input = Console.ReadLine();
            if (input is null or ":exit") return;
            if (input == ":advance")
            {
                Console.WriteLine(world.Advance() ? "Logical time advanced." : "Clock paused or scenario ended.");
                continue;
            }
            if (input == ":pause") { world.Pause(); Console.WriteLine("Clock paused."); continue; }
            if (input == ":resume") { world.Resume(); Console.WriteLine("Clock resumed."); continue; }
            if (input == ":events")
            {
                foreach (var entry in world.Events())
                    Console.WriteLine($"{entry.Id} | T{entry.Tick:D4} | {entry.Summary}");
                continue;
            }
            if (input == ":inventory")
            {
                foreach (var host in world.Inventory())
                    Console.WriteLine($"{host.Id} | {host.Name} | {host.Role} | {host.VirtualAddress}");
                continue;
            }
            if (input == ":topology")
            {
                foreach (var link in world.Topology())
                    Console.WriteLine($"{link.From} <-> {link.To}");
                continue;
            }
            if (input == ":services")
            {
                Console.Write("Virtual host ID: ");
                var hostId = Console.ReadLine();
                if (!world.Inventory().Any(h => h.Id == hostId))
                {
                    Console.WriteLine("Host unavailable in this mandate.");
                    continue;
                }
                foreach (var service in world.ServicesFor(hostId))
                    Console.WriteLine($"{service.Name} | {service.State}");
                continue;
            }
            var result = terminal.Execute(input);
            if (result.Output.Length > 0) Console.WriteLine(result.Output);
        }
    }
}
