using Ghost.Core.Terminal;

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
