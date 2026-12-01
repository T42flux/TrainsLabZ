using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.Backend20;

internal static class SurveyorHighlandProfileRetention98
{
    internal static bool Preserve(
        IReadOnlyDictionary<string, byte[]> original, IReadOnlyDictionary<string, byte[]> saved)
    {
        const string routeTrack = "route/mapfile.trk";
        const string profile = "session/profile.dat";
        const string routeLayers = "route/mapfile.lyr";
        const string profileLayers = "session/profile.lyr";
        if (!original[routeTrack].AsSpan().StartsWith("HPT1"u8) ||
            NativeBytes.Hash(original[routeTrack]) != HighlandProfile4Placement98.TrackSha ||
            NativeBytes.Hash(original[profile]) != HighlandProfile4Placement98.ProfileSha)
            return false;

        // Keep the original layer owner while the saved v4 train records remain
        // opaque to the legacy layer editor. The authoring journal is separate.
        foreach (string member in new[] { routeTrack, profile, routeLayers, profileLayers })
            if (!original[member].AsSpan().SequenceEqual(saved[member]))
                throw new InvalidDataException("Highland's saved profile has a changed member outside its current writer: " + member);

        return true;
    }
}
