using Ghost.Core.Missions;

namespace Ghost.ConsolePrototype;

internal sealed class CampaignStore(string directory)
{
    private string FilePath => Path.Combine(directory, "campaign-v1.json");
    private string Backup => FilePath + ".bak";

    public bool Save(GenesisCampaign campaign)
    {
        try
        {
            var data = CampaignCodec.Encode(campaign);
            Directory.CreateDirectory(directory);
            using (var stream = new FileStream(FilePath + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(data);
                stream.Flush(true);
            }
            if (Read(FilePath, out _))
            {
                File.Copy(FilePath, Backup + ".tmp", true);
                File.Move(Backup + ".tmp", Backup, true);
            }
            File.Move(FilePath + ".tmp", FilePath, true);
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        catch (InvalidOperationException) { return false; }
    }

    public bool Load(out GenesisCampaign? campaign, out bool usedBackup)
    {
        usedBackup = false;
        if (Read(FilePath, out campaign)) return true;
        usedBackup = Read(Backup, out campaign);
        return usedBackup;
    }

    private static bool Read(string path, out GenesisCampaign? campaign)
    {
        campaign = null;
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (stream.Length is <= 0 or > CampaignCodec.MaxBytes) return false;
            var data = new byte[(int)stream.Length];
            stream.ReadExactly(data);
            return stream.ReadByte() == -1 && CampaignCodec.TryDecode(data, out campaign);
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }
}
