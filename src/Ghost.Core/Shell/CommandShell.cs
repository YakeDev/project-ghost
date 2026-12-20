namespace Ghost.Core.Shell;

/// <summary>
/// Executes parsed pipelines against a closed registry of simulated commands.
/// The output of each stage becomes the input of the next. No host process, file or network is reached.
/// </summary>
public sealed class CommandShell
{
    public const int MaxOutputLength = 64 * 1024;

    private readonly Dictionary<string, IShellCommand> _commands = new(StringComparer.Ordinal);
    private readonly IShellFileSystem? _fileSystem;

    public CommandShell(IShellFileSystem? fileSystem, IEnumerable<IShellCommand> commands)
    {
        _fileSystem = fileSystem;
        foreach (var command in commands) _commands[command.Name] = command;
        if (!_commands.ContainsKey("help"))
            _commands["help"] = new DelegateCommand("help", "help", Help);
    }

    public IReadOnlyCollection<string> CommandNames => _commands.Keys;

    public bool Supports(string name) => _commands.ContainsKey(name);

    public ShellResult Execute(string? input)
    {
        if (!ShellParser.TryParse(input, out var line, out var error))
            return ShellResult.Fail(ShellStatus.InvalidInput, error);
        return Execute(line);
    }

    public ShellResult Execute(CommandLine line)
    {
        string? piped = null;
        for (var i = 0; i < line.Stages.Count; i++)
        {
            var stage = line.Stages[i];
            if (!_commands.TryGetValue(stage[0], out var command))
                return ShellResult.Fail(ShellStatus.UnsupportedCommand, $"{stage[0]} : commande inconnue dans la simulation. Tape help.");
            var result = command.Execute(new ShellInvocation(stage.Skip(1).ToArray(), piped, _fileSystem));
            if (!result.IsSuccess) return result;
            if (result.Output.Length > MaxOutputLength)
                return ShellResult.Fail(ShellStatus.InvalidArguments, "Sortie trop longue pour le terminal. Filtre-la avec grep ou head.");
            piped = result.Output;
        }
        return ShellResult.Ok(piped ?? "");
    }

    private ShellResult Help(ShellInvocation invocation)
    {
        if (invocation.Arguments.Count > 0)
            return _commands.TryGetValue(invocation.Arguments[0], out var command)
                ? ShellResult.Ok(command.Usage)
                : ShellResult.Fail(ShellStatus.NotFound, "Pas d'aide pour cette commande.");
        var usages = _commands.Values.Where(c => c.Name != "help").Select(c => c.Usage).Append("help [commande]");
        return ShellResult.Ok(string.Join("\n", usages) + "\nEnchaîne les commandes avec |, par exemple : cat auth.log | grep Failed | wc -l");
    }
}
