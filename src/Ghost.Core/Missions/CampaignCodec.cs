using System.Text.Json;
using System.Text.Json.Serialization;

namespace Ghost.Core.Missions;

[JsonSerializable(typeof(CampaignCheckpoint))]
internal partial class CampaignJsonContext : JsonSerializerContext { }

public static class CampaignCodec
{
    public const int MaxBytes = 4 * 1024 * 1024;
    private static readonly CampaignJsonContext Context = new(new JsonSerializerOptions
    {
        MaxDepth = 16,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    });

    public static byte[] Encode(GenesisCampaign campaign)
    {
        ArgumentNullException.ThrowIfNull(campaign);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(campaign.Checkpoint(), Context.CampaignCheckpoint);
        if (bytes.Length > MaxBytes) throw new InvalidOperationException("Checkpoint exceeds capacity.");
        return bytes;
    }

    public static bool TryDecode(ReadOnlySpan<byte> bytes, out GenesisCampaign? restored)
    {
        restored = null;
        if (bytes.IsEmpty || bytes.Length > MaxBytes) return false;
        try
        {
            return GenesisCampaign.TryRestore(JsonSerializer.Deserialize(bytes, Context.CampaignCheckpoint), out restored);
        }
        catch (JsonException) { return false; }
    }
}
