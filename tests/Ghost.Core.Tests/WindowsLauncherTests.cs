using System.Diagnostics;
using Xunit;

namespace Ghost.Core.Tests;

/// <summary>Exercise the launcher's real PowerShell functions in an isolated temporary profile.</summary>
public sealed class WindowsLauncherTests
{
    private static readonly string Shell = OperatingSystem.IsWindows() ? "powershell.exe" : "pwsh";
    public static bool HasShell => (Environment.GetEnvironmentVariable("PATH") ?? "")
        .Split(Path.PathSeparator).Any(p => File.Exists(Path.Combine(p, Shell)));

    [Fact(Skip = "Requires PowerShell", SkipUnless = nameof(HasShell))]
    public async Task EditorPickerRemembersOnlyValidatedPathsAndRecoversAfterMove()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "scripts", "editor.ps1"))) root = root.Parent;
        Assert.NotNull(root);
        var temp = Directory.CreateTempSubdirectory("ghost-editor-");
        try
        {
            var options = new ProcessStartInfo(Shell)
            {
                WorkingDirectory = root.FullName, UseShellExecute = false,
                RedirectStandardError = true, RedirectStandardOutput = true
            };
            options.Environment["LOCALAPPDATA"] = temp.FullName;
            options.Environment.Remove("GHOST_GODOT");
            options.Environment.Remove("CI");
            options.Environment["OS"] = "Windows_NT";
            options.ArgumentList.Add("-NoProfile");
            options.ArgumentList.Add("-NonInteractive");
            if (OperatingSystem.IsWindows())
            {
                options.ArgumentList.Add("-ExecutionPolicy");
                options.ArgumentList.Add("RemoteSigned");
            }
            options.ArgumentList.Add("-Command");
            options.ArgumentList.Add("""
                $ErrorActionPreference = 'Stop'
                . ./scripts/editor.ps1
                $script:picks = 0
                $script:chosen = ''
                function Select-GhostEditorFile { $script:picks++; return $script:chosen }
                function Resolve-GhostGodot([string]$Godot) {
                    if (!$Godot -or $Godot.Contains('invalid')) { throw 'version rejected' }
                    return $Godot
                }
                function MakeEditor([string]$name) {
                    $dir = Join-Path $env:LOCALAPPDATA $name
                    [void][IO.Directory]::CreateDirectory($dir)
                    $path = Join-Path $dir 'Godot_v4.8-stable_mono_win64_console.exe'
                    [IO.File]::WriteAllText($path, '')
                    return $path
                }
                $script:chosen = MakeEditor 'first location'
                $first = Resolve-GhostRunEditor
                if ($first -ne $script:chosen -or (Resolve-GhostRunEditor) -ne $first -or $script:picks -ne 1) { throw 'cache' }
                $script:chosen = MakeEditor 'invalid'
                $rejected = $false
                try { Resolve-GhostRunEditor -SelectGodot } catch { $rejected = $_.Exception.Message -eq 'version rejected' }
                if (!$rejected -or (Resolve-GhostRunEditor) -ne $first) { throw 'bad overwrite' }
                [IO.File]::Delete($first)
                $next = MakeEditor 'new location'
                $script:chosen = $next -replace '_console.exe$', '.exe'
                if ((Resolve-GhostRunEditor) -ne $next -or $script:picks -ne 3) { throw 'moved' }
                $env:GHOST_GODOT = 'environment'
                if ((Resolve-GhostRunEditor) -ne 'environment') { throw 'env' }
                if ((Resolve-GhostRunEditor -Godot 'manual') -ne 'manual') { throw 'explicit' }
                Write-Output 'GHOST_PICKER_OK'
                """);
            using var process = Process.Start(options)!;
            var stdout = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
            var stderr = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
            await process.WaitForExitAsync(TestContext.Current.CancellationToken);
            Assert.True(process.ExitCode == 0, await stderr);
            Assert.Contains("GHOST_PICKER_OK", await stdout);
        }
        finally { temp.Delete(true); }
    }
}
