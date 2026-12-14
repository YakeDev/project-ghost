using Ghost.Core.Missions;

namespace Ghost.ConsolePrototype;

/// <summary>Trusted local adapter. No user-entered or virtual paths reach this class.</summary>
internal sealed class GenesisStore
{
    private readonly string _directory;
    private string FilePath => Path.Combine(_directory, "genesis-v1.json");
    private string Backup => FilePath + ".bak";

    public GenesisStore(string directory) => _directory = directory;

    public bool TrySave(MissionTimeline timeline, out string message)
    {
        try
        {
            var data = CheckpointCodec.Encode(timeline);
            Directory.CreateDirectory(_directory);
            using (var stream = new FileStream(FilePath + ".tmp", FileMode.Create,
                FileAccess.Write, FileShare.None))
            {
                stream.Write(data);
                stream.Flush(flushToDisk: true);
            }
            if (TryRead(FilePath, out _))
            {
                File.Copy(FilePath, Backup + ".tmp", overwrite: true);
                File.Move(Backup + ".tmp", Backup, overwrite: true);
            }
            File.Move(FilePath + ".tmp", FilePath, overwrite: true);
            message = "Local checkpoint saved.";
            return true;
        }
        catch (IOException) { message = "Checkpoint write failed."; return false; }
        catch (UnauthorizedAccessException) { message = "Checkpoint write denied."; return false; }
        catch (InvalidOperationException) { message = "Checkpoint exceeds capacity."; return false; }
    }

    public bool TryLoad(out MissionTimeline? timeline, out string message)
    {
        if (TryRead(FilePath, out timeline))
        {
            message = "Local checkpoint restored.";
            return true;
        }
        if (TryRead(Backup, out timeline))
        {
            message = "Previous valid checkpoint restored.";
            return true;
        }
        message = "No valid checkpoint. Current session preserved.";
        return false;
    }

    private static bool TryRead(string path, out MissionTimeline? timeline)
    {
        timeline = null;
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (file.Length is <= 0 or > CheckpointCodec.MaxBytes) return false;
            var data = new byte[(int)file.Length];
            file.ReadExactly(data);
            if (file.ReadByte() != -1) return false;
            return CheckpointCodec.TryDecode(data, out timeline);
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }
}
