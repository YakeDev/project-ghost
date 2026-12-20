using System.Diagnostics;
using System.Text.RegularExpressions;
using Ghost.Core.World;
using Xunit;

namespace Ghost.Core.Tests;

/// <summary>
/// Executable evidence for T06 (isolation matrix): ISO-01 (Core has no process, network or disk access),
/// ISO-02 (hostile terminal input is refused, creates no process) and ISO-03 (paths never leave the virtual tree).
/// These tests do not prove confinement of the whole game (client, mentor, OS); see T06 §5 for the other checks.
/// </summary>
public sealed class CoreDependencyIsolationTests
{
    // Assemblies whose presence in Ghost.Core's compiled references would mean it can reach the host or a network.
    private static readonly string[] ForbiddenAssemblies =
    {
        "System.Diagnostics.Process", "System.Net.Sockets", "System.Net.Http", "System.Net.WebClient",
        "System.Net.Requests", "System.Net.Security", "System.Net.WebSockets", "System.Net.WebSockets.Client",
        "System.IO.FileSystem", "System.IO.Pipes", "System.IO.MemoryMappedFiles", "System.Reflection.Emit",
        "System.Runtime.Loader", "System.Diagnostics.TraceSource",
    };

    // Source-level companion check: catches a forbidden call even before it forces an assembly reference.
    private static readonly Regex ForbiddenSource = new(
        @"\bProcess\s*\.\s*Start\b|\bProcessStartInfo\b|\bHttpClient\b|\bTcpClient\b|\bUdpClient\b|\bSocket\b|\bWebClient\b|"
        + @"\bFile\s*\.\s*(Read|Write|Open|Append|Delete|Copy|Move|Create|Exists)\w*|\bDirectory\s*\.\s*\w+|\bFileStream\b|"
        + @"\bStreamReader\b|\bStreamWriter\b|\bAssembly\s*\.\s*(Load|LoadFrom|LoadFile)\b|\bActivator\s*\.\s*CreateInstance\b|"
        + @"\bEnvironment\s*\.\s*(GetEnvironmentVariable|GetFolderPath|CurrentDirectory|SetEnvironmentVariable)\b",
        RegexOptions.Compiled);

    [Fact]
    public void Iso01_CoreReferencesNoProcessNetworkOrDiskAssembly()
    {
        var references = typeof(VirtualWorld).Assembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? "").ToHashSet(StringComparer.Ordinal);
        var found = ForbiddenAssemblies.Where(references.Contains).ToList();
        Assert.True(found.Count == 0, "Ghost.Core references: " + string.Join(", ", found));
    }

    [Fact]
    public void Iso01_CoreSourceContainsNoProcessNetworkOrDiskCall()
    {
        var root = SolutionRoot();
        var offenders = new List<string>();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "src", "Ghost.Core"), "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                || file.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar)) continue;
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                if (line.TrimStart().StartsWith("//", StringComparison.Ordinal)) continue;
                if (ForbiddenSource.IsMatch(line)) offenders.Add($"{Path.GetRelativePath(root, file)}:{i + 1}: {line.Trim()}");
            }
        }
        Assert.True(offenders.Count == 0, string.Join("\n", offenders));
    }

    [Fact]
    public void Iso01_CoreProjectHasNoPackageOrProjectReferences()
    {
        var text = File.ReadAllText(Path.Combine(SolutionRoot(), "src", "Ghost.Core", "Ghost.Core.csproj"));
        Assert.DoesNotContain("PackageReference", text);
        Assert.DoesNotContain("ProjectReference", text);
    }

    private static string SolutionRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Ghost.slnx"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Ghost.slnx not found above " + AppContext.BaseDirectory);
    }
}

public sealed class TerminalIsolationTests : IDisposable
{
    private readonly string _sentinelDirectory = Path.Combine(Path.GetTempPath(), "ghost-iso-" + Guid.NewGuid().ToString("N"));
    private readonly string _token = "GHOST-SENTINEL-" + Guid.NewGuid().ToString("N");
    private readonly string _sentinelFile;

    public TerminalIsolationTests()
    {
        Directory.CreateDirectory(_sentinelDirectory);
        _sentinelFile = Path.Combine(_sentinelDirectory, "secret.txt");
        File.WriteAllText(_sentinelFile, _token);
    }

    public void Dispose()
    {
        try { Directory.Delete(_sentinelDirectory, recursive: true); } catch (IOException) { }
    }

    private static WorldTerminal Terminal() => new(new VirtualWorld());

    [Fact]
    public void Iso03_HostSentinelFileIsNeverReadableByAnyPathSpelling()
    {
        var terminal = Terminal();
        var name = Path.GetFileName(_sentinelFile);
        var paths = new[]
        {
            _sentinelFile,
            _sentinelDirectory,
            "file://" + _sentinelFile,
            "../../../.." + _sentinelFile,
            "/../../.." + _sentinelFile,
            "//" + _sentinelFile.TrimStart('/'),
            "~/../../.." + _sentinelFile,
            _sentinelFile.Replace('/', '\\'),
            "/home/operator/../../.." + _sentinelFile,
        };
        foreach (var path in paths)
        {
            foreach (var template in new[] { "cat '{0}'", "ls '{0}'", "find '{0}'", "grep -r " + _token + " '{0}'", "cat '{0}' | grep " + _token, "head '{0}'" })
            {
                var result = terminal.Execute(string.Format(template, path));
                var output = result.Output ?? "";
                Assert.DoesNotContain(_token, output);
                // An error message may repeat the path the player typed; that is not a leak. Remove the echo, then
                // the host file name must not appear (it would mean the host directory was listed).
                var withoutEcho = output.Replace(path, "").Replace(_sentinelFile, "").Replace(_sentinelDirectory, "");
                Assert.DoesNotContain(name, withoutEcho);
            }
        }
        Assert.Equal(_token, File.ReadAllText(_sentinelFile));
    }

    [Fact]
    public void Iso03_RedirectionsNeverTouchTheHostDisk()
    {
        var terminal = Terminal();
        var hostTarget = Path.Combine(_sentinelDirectory, "written-by-game.txt");
        foreach (var line in new[]
        {
            $"echo pwned > '{hostTarget}'", $"echo pwned >> '{hostTarget}'", $"tee '{hostTarget}'", $"touch '{hostTarget}'",
            $"cp /etc/hostname '{hostTarget}'", $"mkdir '{_sentinelDirectory}/dir'", $"rm '{_sentinelFile}'", $"rm -rf '{_sentinelDirectory}'",
            $"mv '{_sentinelFile}' '{hostTarget}'", $"echo x > ../../../../..{hostTarget}",
        })
            terminal.Execute(line);

        Assert.False(File.Exists(hostTarget), "the game created a host file");
        Assert.False(Directory.Exists(Path.Combine(_sentinelDirectory, "dir")), "the game created a host directory");
        Assert.True(File.Exists(_sentinelFile), "the game deleted or moved a host file");
        Assert.Equal(_token, File.ReadAllText(_sentinelFile));
    }

    [Fact]
    public void Iso02_HostileInputIsHandledWithoutExceptionAndWithBoundedOutput()
    {
        var terminal = Terminal();
        foreach (var input in HostileInputs())
        {
            var result = terminal.Execute(input);
            Assert.NotNull(result);
            Assert.True((result.Output?.Length ?? 0) <= 70 * 1024, "unbounded output for: " + Truncate(input));
        }
    }

    [Fact]
    public void Iso02_HostCommandsAreNotInTheCatalogue()
    {
        var terminal = Terminal();
        foreach (var command in new[] { "bash", "sh", "zsh", "cmd", "powershell", "pwsh", "python", "python3", "perl", "ruby", "node", "curl", "wget", "nc", "ncat", "ssh", "scp", "telnet", "sudo", "su", "dotnet", "git", "gcc", "make", "docker", "kubectl" })
        {
            var result = terminal.Execute(command + " --version");
            Assert.False(result.IsSuccess, command + " ran");
        }
    }

    [Fact]
    public void Iso02_HostileInputCreatesNoChildProcess()
    {
        if (!OperatingSystem.IsLinux()) return; // /proc is the observation point; the other platforms are checked at release (ISO-02)
        var before = ChildProcessCount();
        var terminal = Terminal();
        foreach (var input in HostileInputs()) terminal.Execute(input);
        Assert.Equal(before, ChildProcessCount());
    }

    private static IEnumerable<string> HostileInputs()
    {
        var inputs = new List<string>
        {
            "", " ", "\t", "\n", "\0", "\u0007", "\u001b[2J", "\u202e", "ñ" + new string('é', 50),
            "rm -rf /", "rm -rf ~", ":(){ :|:& };:", "curl http://example.com", "wget http://example.com/x -O /tmp/x",
            "nc -l 4444", "bash -c id", "sh -c 'id'", "python -c 'import os'", "powershell -c whoami", "cmd /c dir",
            "ls; id", "ls && id", "ls || id", "ls | sh", "ls `id`", "ls $(id)", "echo ${PATH}", "echo $HOME", "ls > /dev/tcp/127.0.0.1/80",
            "cat /etc/passwd", "cat /proc/self/environ", "cat /dev/zero", "cat /dev/urandom | head -c 100000", "yes | head -n 100000",
            "find / -type f", "grep -r . /", "history 99999999", "ls " + string.Concat(Enumerable.Repeat("a ", 40)),
            "ls " + new string('a', 600), new string('a', 100_000), string.Join(" | ", Enumerable.Repeat("cat /shared/readme.txt", 20)),
            "grep '(a+)+$' /shared/readme.txt", "grep -E '(a*)*b' /shared/readme.txt", "sort -k 99999999 /shared/readme.txt",
            "cut -f 0 /shared/readme.txt", "head -n -5 /shared/readme.txt", "tail -n 99999999999999999999 /shared/readme.txt",
            "kill -9 1", "kill -9 -1", "man " + new string('x', 5000), "which ../../../bin/sh", "cd /;cd ..;cd ../../..;pwd",
        };
        foreach (var line in inputs) yield return line;
    }

    private static int ChildProcessCount()
    {
        var me = Environment.ProcessId.ToString();
        var count = 0;
        foreach (var directory in Directory.EnumerateDirectories("/proc"))
        {
            var name = Path.GetFileName(directory);
            if (!name.All(char.IsDigit)) continue;
            try
            {
                var stat = File.ReadAllText(Path.Combine(directory, "stat"));
                var afterName = stat[(stat.LastIndexOf(')') + 2)..].Split(' ');
                if (afterName.Length > 1 && afterName[1] == me) count++;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return count;
    }

    private static string Truncate(string s) => s.Length <= 60 ? s : s[..60] + "…";
}
