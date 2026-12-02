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

        foreach (string member in new[] { routeTrack, profile })
            if (!original[member].AsSpan().SequenceEqual(saved[member]))
                throw new InvalidDataException("Highland's saved profile has a changed member outside its current writer: " + member);

        // Both v4 bank layouts hold membership, identity and the opaque tail
        // fixed, including when the editor baseline came from an earlier edit.
        RequireHighlandLayerShape(original[routeLayers], 1);
        RequireHighlandLayerShape(original[profileLayers], 2);
        RequireHighlandLayerShape(saved[routeLayers], 1);
        RequireHighlandLayerShape(saved[profileLayers], 2);
        return true;
    }

    private static void RequireHighlandLayerShape(byte[] bytes, int bank)
    {
        if (new SurveyorNativeLayers(bytes, bank).Version != 4)
            throw new InvalidDataException("Highland's saved layers require the original LYR4 bank shape.");
    }
}
