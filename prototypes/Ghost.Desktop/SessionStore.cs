using System.Text.Json;
using System.Text.Json.Serialization;
using Ghost.Core.Terminal;

namespace Ghost.Desktop;

internal sealed record SessionSnapshot(int Version, string[] Commands, string Note);

[JsonSerializable(typeof(SessionSnapshot))]
internal partial class SnapshotJsonContext : JsonSerializerContext { }

internal sealed class SessionStore
{
    public const int MaxCommands = 80;
    public const int MaxNoteLength = 4096;
    private const int MaxBytes = 65536;
    private readonly string _file;
    internal SessionStore(string trustedFile) => _file = trustedFile;
    private string Backup => _file + ".bak";
    private string Temp => _file + ".tmp";
    private string BackupTemp => Backup + ".tmp";

    public (SessionSnapshot Snapshot, string Status, bool RequiresConfirmation) Load()
    {
        if (TryRead(_file, out var primary))
            return (primary!, "Saved session restored.", false);
        if (TryRead(Backup, out var backup))
            return (backup!, "Previous session restored; primary missing or invalid.", false);
        var invalid = File.Exists(_file) || File.Exists(Backup);
        return (new(1, Array.Empty<string>(), ""),
            invalid ? "No valid save. New session opened; save explicitly to replace."
                : "New local session.", invalid);
    }

    public bool Save(SessionSnapshot snapshot)
    {
        if (!IsValid(snapshot)) return false;
        try
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(snapshot, SnapshotJsonContext.Default.SessionSnapshot);
            if (bytes.Length > MaxBytes) return false;
            using (var stream = new FileStream(Temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }
            // Preserve the previous valid save; do not replace a valid backup
            // with corrupt primary content after recovery.
            if (TryRead(_file, out _))
            {
                File.Copy(_file, BackupTemp, overwrite: true);
                File.Move(BackupTemp, Backup, overwrite: true);
            }
            File.Move(Temp, _file, overwrite: true);
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    private static bool TryRead(string path, out SessionSnapshot? value)
    {
        value = null;
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (stream.Length > MaxBytes) return false;
            using var buffer = new MemoryStream();
            var block = new byte[4096];
            int count;
            while ((count = stream.Read(block, 0, block.Length)) != 0)
            {
                if (buffer.Length + count > MaxBytes) return false;
                buffer.Write(block, 0, count);
            }
            value = JsonSerializer.Deserialize(buffer.ToArray(), SnapshotJsonContext.Default.SessionSnapshot);
            return IsValid(value);
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        catch (JsonException) { return false; }
    }

    private static bool IsValid(SessionSnapshot? value)
    {
        if (value is null || value.Version != 1 || value.Commands is null ||
            value.Commands.Length > MaxCommands || value.Note is null ||
            value.Note.Length > MaxNoteLength) return false;
        var terminal = new VirtualTerminal();
        return value.Commands.All(c => c is not null && terminal.Execute(c).IsSuccess);
    }
}
