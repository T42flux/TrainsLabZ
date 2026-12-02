using System.Collections.Frozen;
using System.Text.Json;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

/// <summary>Owned decoded source specifications, not borrowed native addresses.
/// Shape resource acquisition and later asynchronous readiness are separate.</summary>
public sealed class SourceBridgeSpecifications
{
    public sealed record Specification(float Height,string Kind,string ConfigSha256)
    {
        internal ExternalBridgeConstruction98? Construction98 { get; init; }
    }

    internal sealed record ExternalBridgeConstruction98(
        TrainzLab.Engine.Surveyor.Native.SurveyorNativeKuid Carried, float[] Offsets, bool[] Directions);
    private readonly IReadOnlyDictionary<string,string> routes;
    public IReadOnlyDictionary<string,Specification> Specifications { get; }
    private SourceBridgeSpecifications(Dictionary<string,string> routes,Dictionary<string,Specification> specs)
    {this.routes=routes.ToFrozenDictionary();Specifications=specs.ToFrozenDictionary();}

    public static SourceBridgeSpecifications Load(string path)
    {
        using var doc=JsonDocument.Parse(File.ReadAllBytes(path));var root=doc.RootElement;
        if(root.GetProperty("schema").GetString()!="source-bridge-specs/1")throw new InvalidDataException("Unsupported source specification registry.");
        var routes=root.GetProperty("routes").EnumerateObject().ToDictionary(p=>p.Name,p=>p.Value.GetString()!);
        var specs=root.GetProperty("specs").EnumerateObject().ToDictionary(p=>p.Name,p=>
        {
            float height=BitConverter.UInt32BitsToSingle(p.Value.GetProperty("heightBits").GetUInt32());
            string hash=p.Value.GetProperty("sourceSha256").GetString()!,kind=p.Value.GetProperty("kind").GetString()!;
            if(!float.IsFinite(height)||hash.Length!=64||hash.Any(c=>!Uri.IsHexDigit(c)))throw new InvalidDataException("Invalid source specification input.");
            var specification = new Specification(height, kind, hash);
            if (!p.Value.TryGetProperty("construction", out var construction)) return specification;
            if (kind != "bridge") throw new InvalidDataException("Construction requires a source bridge specification.");
            float[] offsets = construction.GetProperty("offsetBits").EnumerateArray()
                .Select(value => BitConverter.UInt32BitsToSingle(value.GetUInt32())).ToArray();
            bool[] directions = construction.GetProperty("directions").EnumerateArray()
                .Select(value => value.GetBoolean()).ToArray();
            var carried = construction.GetProperty("carriedWire");
            string? key = carried.GetString();
            TrainzLab.Engine.Surveyor.Native.SurveyorNativeKuid resource = default;
            if (key is not null)
            {
                var words = key.Split(':');
                if (words.Length != 2 || !int.TryParse(words[0], System.Globalization.NumberStyles.Integer,
                        System.Globalization.CultureInfo.InvariantCulture, out int packed) ||
                    !uint.TryParse(words[1], System.Globalization.NumberStyles.None,
                        System.Globalization.CultureInfo.InvariantCulture, out uint content))
                    throw new InvalidDataException("Invalid source bridge carried wire.");
                resource = new(content, unchecked((uint)packed));
                if (LocalBridgeDefinition98.Wire(resource) != key || key == p.Name)
                    throw new InvalidDataException("Invalid source bridge carried resource.");
            }
            if (offsets.Length > byte.MaxValue || offsets.Any(offset => !float.IsFinite(offset)) ||
                (key is null) != (offsets.Length == 0) || directions.Length > offsets.Length)
                throw new InvalidDataException("Invalid source bridge lane construction.");
            return specification with { Construction98 = new(resource, offsets, directions) };
        });
        return new(routes,specs);
    }

    internal static SourceBridgeSpecifications LoadExternal98(string mapDir, string map,
        AuthoredRouteData? source, JsonElement declaration)
    {
        if (source is null) throw new InvalidDataException("External bridge policy requires an authored route.");
        string file = Path.Combine(mapDir, "source_bridge_specs.json");
        if (UserSessionSourceCoordinator93.HashFile(file, 2 * 1024 * 1024) != declaration.GetProperty("manifestSha256").GetString())
            throw new InvalidDataException("External bridge specifications differ from the package identity.");
        var specs = Load(file);
        if (specs.routes.Count != 1 || !specs.routes.TryGetValue(map, out var hash) || hash != source.Sha256)
            throw new InvalidDataException("External bridge policy is bound to another source route.");
        _ = specs.Bind(map, source);
        return specs;
    }

    public static SourceBridgeSpecifications? LoadOptional(string assetsDir,string map,AuthoredRouteData? source)
    {
        string path=Path.Combine(assetsDir,"catalog","source_bridge_specs.json");
        if(source is null||!File.Exists(path))return null;
        var specifications=Load(path);
        if (AssetLoader.OriginalSplineSupplementDirectory98(Path.Combine(assetsDir, "catalog")) is { } directory)
        {
            var combined = specifications.Specifications.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
            foreach (var (key, added) in Load(Path.Combine(directory, "source_bridge_specs.json")).Specifications)
                if (!combined.TryAdd(key, added) &&
                    (combined[key].Height != added.Height || combined[key].Kind != added.Kind))
                    throw new InvalidDataException("Supplement changes original bridge specification " + key);
            specifications = new(specifications.routes.ToDictionary(p => p.Key, p => p.Value), combined);
        }
        string catalog = Path.Combine(assetsDir, "catalog");
        string ros = Path.Combine(catalog, "surveyor-rosworth-scenery98", "source_bridge_specs.json");
        if (!File.Exists(ros) && Directory.GetParent(Path.TrimEndingDirectorySeparator(assetsDir)) is
            { Name: "surveyor-contexts", Parent: { } installation })
            ros = Path.Combine(installation.FullName, "catalog", "surveyor-rosworth-scenery98", "source_bridge_specs.json");
        if (File.Exists(ros))
        {
            var combined = specifications.Specifications.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
            foreach (var (key, entry) in Load(ros).Specifications)
                if (!combined.TryAdd(key, entry) && (combined[key].Height != entry.Height || combined[key].Kind != entry.Kind))
                    throw new InvalidDataException("Rosworth supplement changes original bridge specification " + key);
            specifications = new(specifications.routes.ToDictionary(p => p.Key, p => p.Value), combined);
        }
        _=specifications.Bind(map,source); // Validate current route identity and full bridge coverage.
        return specifications;
    }

    internal static SourceBridgeSpecifications? IncludeLocalBridges98(SourceBridgeSpecifications? original,
        string map, AuthoredRouteData? source, IReadOnlyDictionary<string, SplineAssetInfo> splines)
    {
        var installed = splines.Values.Where(asset => asset.LocalBridge98 is not null).ToArray();
        if (installed.Length == 0 || source is null) return original;
        if (original is null && source.Links.Values.Any(link => link.Kind == "rBkt"))
            throw new InvalidDataException("Original bridge specifications are required before adding local bridges.");
        var routes = original?.routes.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal) ??
            new Dictionary<string, string>(StringComparer.Ordinal) { [map] = source.Sha256 };
        var specs = original?.Specifications.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal) ??
            new Dictionary<string, Specification>(StringComparer.Ordinal);
        foreach (var asset in installed)
        {
            var bridge = asset.LocalBridge98!;
            if (!specs.TryAdd(asset.Kuid, new(bridge.Height, "bridge", bridge.SourceSha256)))
                throw new InvalidDataException("Local bridge collides with an original bridge specification: " + asset.Kuid);
        }
        return new(routes, specs);
    }

    /// <summary>build96: Surveyor-edited track of a registered map (each bridge still needs its KUID specification).</summary>
    public static bool AllowEditedRoutes96 {get;set;}=true;
    public IReadOnlyDictionary<uint,NativeSourceBridgeProjection> Bind(string map,AuthoredRouteData source)
        =>Bind(map,source,null);
    public IReadOnlyDictionary<uint,NativeSourceBridgeProjection> Bind(string map,AuthoredRouteData source,UserTrackSourceInput93? userTrack)
    {
        var originalPolicySource=userTrack?.OriginalForBridgePolicy(map,source)??source;
        if(!routes.TryGetValue(map,out var hash)&&map!=TrainzLab.Engine.NativeRouteContent111.NewRoute97f1||hash!=originalPolicySource.Sha256&&!AllowEditedRoutes96)/* build97-fix1: the blank template has no original bridges */throw new InvalidDataException("Source specification registry is not bound to this route.");
        return source.Links.Values.Where(l=>l.Kind=="rBkt").ToDictionary(l=>l.Id,l=>
        {
            if(!Specifications.TryGetValue(l.Kuid,out var spec)||spec.Kind!="bridge")
                throw new InvalidDataException("Missing or unsupported actual BridgeSpec metadata: "+l.Kuid);
            return new NativeSourceBridgeProjection(spec.Height,true);
        });
    }
}
