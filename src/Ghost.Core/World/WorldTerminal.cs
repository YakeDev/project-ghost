namespace Ghost.Core.World;

/// <summary>Small read-only internal interpreter, independent of the GEN-01 spike terminal.</summary>
public sealed class WorldTerminal
{
    private readonly VirtualWorld _world;
    public string WorkingDirectory { get; private set; } = "/home/operator";
    public WorldTerminal(VirtualWorld world) => _world = world;

    public WorldResult Execute(string? input)
    {
        if (string.IsNullOrWhiteSpace(input) || input.Length > 256 || input.Any(char.IsControl))
            return new(WorldStatus.InvalidInput, "Invalid input.");
        var parts = input.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var user = _world.Operator;
        var cwd = WorkingDirectory;
        switch (parts[0])
        {
            case "pwd" when parts.Length == 1: return new(WorldStatus.Success, cwd);
            case "whoami" when parts.Length == 1: return new(WorldStatus.Success, user.Name);
            case "ls" when parts.Length is 1 or 2:
                return _world.Files.List(user, cwd, parts.Length == 1 ? "." : parts[1]);
            case "cat" when parts.Length == 2: return _world.Files.Read(user, cwd, parts[1]);
            case "cd" when parts.Length == 2:
                var result = _world.Files.ChangeDirectory(user, cwd, parts[1]);
                if (result.IsSuccess) WorkingDirectory = result.Output;
                return result.IsSuccess ? new(WorldStatus.Success, "") : result;
            case "grep" when parts.Length == 3:
                // Literal text matching, not regular expressions or a shell.
                var read = _world.Files.Read(user, cwd, parts[2]);
                if (!read.IsSuccess) return read;
                return new(WorldStatus.Success, string.Join("\n",
                    read.Output.Split('\n').Where(line => line.Contains(parts[1], StringComparison.Ordinal))));
            case "help" when parts.Length == 1:
                return new(WorldStatus.Success, "pwd\nwhoami\nls [path]\ncd <path>\ncat <file>\ngrep <literal> <file>\nhelp");
            default: return new(WorldStatus.InvalidInput, "Unsupported command or arguments. Type help.");
        }
    }
}
