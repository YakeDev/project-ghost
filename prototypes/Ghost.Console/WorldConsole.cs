using Ghost.Core.World;

namespace Ghost.ConsolePrototype;

internal static class WorldConsole
{
    public static void Run()
    {
        var world = new VirtualWorld();
        var terminal = new WorldTerminal(world);
        Console.WriteLine("GHOST / Virtual World Laboratory v0.1");
        Console.WriteLine("SIMULATION / OFFLINE / fictional resources only");
        Console.WriteLine("Type help for virtual commands. :inventory, :services, :topology, :exit for preview controls.");
        while (true)
        {
            Console.Write($"operator@ghost:{terminal.WorkingDirectory}$ ");
            var input = Console.ReadLine();
            if (input is null or ":exit") return;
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
                if (world.InspectHost(hostId) is null)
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
