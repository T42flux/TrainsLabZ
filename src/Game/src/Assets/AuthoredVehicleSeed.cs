using System.Text.Json;

namespace TrainzLab.Assets;

/// <summary>Immutable session input, independent of generated track.bin edges.
/// Both the serialized coordinate and the exporter's resolved coordinate are
/// retained. This is provenance and an initial native-mover input, not a claim
/// that the current fitted gameplay pose has advanced in the native domain.</summary>
public sealed record AuthoredVehicleSeed(int Version, string SessionSha256, string ProfileSha256,
    int RecordOffset, uint Handle, uint DistanceBits, bool Forward,
    uint ResolvedHandle, uint ResolvedDistanceBits, bool ResolvedForward, bool Legacy)
{
    public static AuthoredVehicleSeed Read(JsonElement row, string sessionSha256, string profileSha256)
    {
        var seed = new AuthoredVehicleSeed(1, sessionSha256, profileSha256,
            row.GetProperty("sourceOffset").GetInt32(), row.GetProperty("handle").GetUInt32(),
            BitConverter.SingleToUInt32Bits(row.GetProperty("distance").GetSingle()),
            row.GetProperty("forward").GetBoolean(), row.GetProperty("resolvedHandle").GetUInt32(),
            BitConverter.SingleToUInt32Bits(row.GetProperty("resolvedDistance").GetSingle()),
            row.GetProperty("resolvedForward").GetBoolean(), row.GetProperty("legacy").GetBoolean());
        seed.Validate();
        return seed;
    }

    public void Validate()
    {
        if (Version != 1 || SessionSha256 is null || SessionSha256.Length != 64 ||
            SessionSha256.Any(c => !Uri.IsHexDigit(c)) || RecordOffset < 0 ||
            ProfileSha256 is null || ProfileSha256.Length != 64 || ProfileSha256.Any(c=>!Uri.IsHexDigit(c)) ||
            Handle > int.MaxValue || ResolvedHandle > int.MaxValue ||
            !ValidDistance(DistanceBits) || !ValidDistance(ResolvedDistanceBits))
            throw new InvalidDataException("Invalid authored vehicle seed/version/fingerprint.");
    }

    private static bool ValidDistance(uint bits)
        => float.IsFinite(BitConverter.UInt32BitsToSingle(bits)) &&
           BitConverter.UInt32BitsToSingle(bits) >= 0;

    /// <summary>Absent in legacy saves. A present seed must identify the same
    /// source input; restoring gameplay poses never replaces that input.</summary>
    public static void ValidateSaved(AuthoredVehicleSeed? saved, AuthoredVehicleSeed? bound)
    {
        if (saved is null) return;
        saved.Validate();
        if (saved != bound)
            throw new InvalidDataException("Saved authored vehicle input differs from the loaded session.");
    }
}
