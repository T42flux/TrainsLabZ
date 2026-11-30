using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Original generated TrainCarSpec bounds and centre, keyed by source
/// traincar KUID. These are loaded resource bounds, including authored resource
/// transforms and animation bounds, rather than the renderer's vertex bounds.
/// The two fix2imports use a separately pinned, explicitly port-generated source
/// resource envelope; it is not represented as an original captured cache.</summary>
public sealed class NativeTrainCarShapeSpecification
{
    public const string RelativePath = "physics/traincar-shape-v1.json";
    public sealed record Profile(string Kuid, Vector3 LoadedMinimum,
        Vector3 LoadedMaximum, Vector3 LoadedCentre)
    {
        public string Provenance {get;init;}="original-generated-cache";
    }
    private readonly Dictionary<string, Profile> _profiles = new(StringComparer.Ordinal);

    public NativeTrainCarShapeSpecification(string assetRoot)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(assetRoot, RelativePath)));
        var root = document.RootElement;
        if (root.GetProperty("schema").GetString() != "trainzlab-native-traincar-shape/1")
            throw new InvalidDataException("Unsupported original traincar shape schema");
        foreach (var row in root.GetProperty("profiles").EnumerateObject())
        {
            var p = row.Value;
            var minimum = ReadVector(p.GetProperty("loadedMinimum"));
            var maximum = ReadVector(p.GetProperty("loadedMaximum"));
            var centre = ReadVector(p.GetProperty("loadedCentre"));
            if (minimum.X >= maximum.X || minimum.Y >= maximum.Y || minimum.Z >= maximum.Z)
                throw new InvalidDataException("Invalid original traincar shape bounds: " + row.Name);
            _profiles.Add(row.Name, new(row.Name, minimum, maximum, centre));
        }
        string imported=Path.Combine(assetRoot,"physics","imported-source-shape922.json");
        if(File.Exists(imported))
        {
            byte[] bytes=File.ReadAllBytes(imported);
            if(!Convert.ToHexString(SHA256.HashData(bytes)).Equals("9df011556cba54fe2050e7c1da0a84cef82694318529dbcd84526c954baddbe1",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Imported source-resource envelope changed.");
            using var extension=JsonDocument.Parse(bytes);var extra=extension.RootElement;
            if(extra.GetProperty("schema").GetString()!="port-imported-source-shape922/1")throw new InvalidDataException("Unknown imported shape source.");
            foreach(var row in extra.GetProperty("profiles").EnumerateObject())
            {
                var p=row.Value;Vector3 min=ReadVector(p.GetProperty("minimum")),max=ReadVector(p.GetProperty("maximum")),centre=ReadVector(p.GetProperty("centre"));
                if(row.Name is not("79563:1185" or "79563:1226")||_profiles.ContainsKey(row.Name)||min.X>=max.X||min.Y>=max.Y||min.Z>=max.Z||p.GetProperty("generation").GetString()!="port-imported-source-resource-envelope922"||p.GetProperty("nativeGeneratedCacheParity").GetBoolean())throw new InvalidDataException("Imported envelope cannot replace an original shape or claim captured parity.");
                _profiles.Add(row.Name,new(row.Name,min,max,centre){Provenance="port-imported-source-resource-envelope922"});
            }
        }
    }

    /// <summary>False means the original profile is unavailable or unaudited.
    /// The caller must preserve that boundary; no render or radius fallback is supplied.
    /// Imported envelopes remain explicitly distinguishable by Profile.Provenance.</summary>
    public bool TryGetForTraincar(string traincarKuid, out Profile? profile) =>
        _profiles.TryGetValue(traincarKuid, out profile);

    private static Vector3 ReadVector(JsonElement value)
    {
        if (value.GetArrayLength() != 3)
            throw new InvalidDataException("Original traincar shape vector must have three components");
        var result = new Vector3(value[0].GetSingle(), value[1].GetSingle(), value[2].GetSingle());
        if (!float.IsFinite(result.X) || !float.IsFinite(result.Y) || !float.IsFinite(result.Z))
            throw new InvalidDataException("Nonfinite original traincar shape vector");
        return result;
    }
}
