using System.Text.Json;
using System.Text.Json.Serialization;

namespace Ghost.Core.Missions;

[JsonSerializable(typeof(MissionCheckpoint))]
internal partial class CheckpointJsonContext : JsonSerializerContext { }

/// <summary>Pure serialization boundary. Storage location belongs to a trusted adapter.</summary>
public static class CheckpointCodec
{
    public const int MaxBytes = 2 * 1024 * 1024;
    private static readonly CheckpointJsonContext Context = new(new JsonSerializerOptions
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 16
    });

    public static byte[] Encode(MissionTimeline timeline)
    {
        ArgumentNullException.ThrowIfNull(timeline);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(timeline.Checkpoint(), Context.MissionCheckpoint);
        if (bytes.Length > MaxBytes) throw new InvalidOperationException("Checkpoint exceeds capacity.");
        return bytes;
    }

    public static bool TryDecode(ReadOnlySpan<byte> bytes, out MissionTimeline? restored)
    {
        restored = null;
        if (bytes.IsEmpty || bytes.Length > MaxBytes) return false;
        try
        {
            var checkpoint = JsonSerializer.Deserialize(bytes, Context.MissionCheckpoint);
            return MissionTimeline.TryRestore(checkpoint, out restored);
        }
        catch (JsonException) { return false; }
    }
}
