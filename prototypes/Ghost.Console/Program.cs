using Ghost.Core.Terminal;

if (args.Contains("--campaign", StringComparer.Ordinal))
{
    Ghost.ConsolePrototype.CampaignConsole.Run();
    return;
}

if (args.Contains("--operation", StringComparer.Ordinal))
{
    Ghost.ConsolePrototype.OperationConsole.Run(args);
    return;
}

if (args.Contains("--world", StringComparer.Ordinal))
{
    Ghost.ConsolePrototype.WorldConsole.Run();
    return;
}

if (args.Contains("--genesis", StringComparer.Ordinal))
{
    Ghost.ConsolePrototype.GenesisConsole.Run();
    return;
}

var terminal = new VirtualTerminal();
Console.WriteLine("GHOST // Genesis — terminal spike v0.0.1");
Console.WriteLine("OFFLINE / SIMULATION — synthetic files only");
Console.WriteLine("Type help for commands, exit to close the prototype.");
while (true)
{
    Console.Write($"{VirtualTerminal.Prompt} ");
    var input = Console.ReadLine();
    if (input is null || input.Trim() == "exit")
        break;

    var result = terminal.Execute(input);
    Console.WriteLine(result.Output);
}
