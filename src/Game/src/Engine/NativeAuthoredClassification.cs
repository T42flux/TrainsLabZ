using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>The authored classifier for the track-object classification word, now that its
/// source is known.
///
/// The word is not computed by code at refresh time: the capture join showed it is
/// assembled from the object's AUTHORED ASSET when the object is created. That is why no
/// store to +0x18 exists in the corpus, why the value is stable across captured moments,
/// why the exact words appear only in runtime memory, and why no vtable slot writes them.
/// (See docs/handoffs/SIGNAL-POLICY-DECODED-20261017.md.)
///
/// The one bit this work was chasing has a concrete meaning, measured on the real scene:
/// the 13 blocking objects are exactly the 12 instances of asset -1:101152 (mesh
/// `rail_end.im`) plus the single -1:110006 (name `Tside_Rail_End`, mesh `rail_end_uk.im`).
/// A rail end - a buffer stop - genuinely blocks the track search, so the scanner records
/// it as a blocker ahead and sets 0x8000. Ordinary signals (Signal_QR_04, Signal_BR_2, ...)
/// never carry it.
///
/// The low words are the captured values: every non-rail-end MOSignal has
/// <see cref="SignalWord"/> = 0x1805 (signal 0x1000, consist 0x800, scanner bits 0x4 and
/// 0x1 - the 0x4 writer is not recovered, so the measured word is carried rather than
/// rebuilt from the three known bits) and every rail-end MOSignal has 0x9805 = the same
/// plus 0x8000. The captured words also carry
/// marker bits above 0x100000 (0x82000000 and neighbours); no decoded consumer masks them,
/// their meaning is not recovered, and this classifier leaves them at zero rather than
/// inventing them - callers that need them must supply an exact word.
///
/// The classifier refuses rather than guesses: an unknown asset name or a kind whose word
/// has not been recovered throws naming itself, so a caller cannot silently classify a
/// junction or an industry with a signal word.</summary>
public sealed class NativeAuthoredClassification
{
    /// <summary>Low word of every non-blocking MOSignal, from the captured instances.</summary>
    public const ulong SignalWord = 0x1805;
    /// <summary>Low word of every blocking (rail-end) MOSignal.</summary>
    public const ulong RailEndWord = 0x9805;
    /// <summary>The scanner's blocking bit (decoded consumer 0x56d468).</summary>
    public const ulong BlockingBit = 0x8000;
    /// <summary>The signal bit the consumer tests to read policy (0x56d468).</summary>
    public const ulong SignalBit = 0x1000;
    /// <summary>The consist bit (native 0x4c2504 writes it); present on MOSignal words.</summary>
    public const ulong ConsistBit = 0x800;
    /// <summary>The scanner's returned-object bit.</summary>
    public const ulong ReturnedBit = 0x1;
    /// <summary>The classification word of a vehicle (consist car). Every one of the 81
    /// cars in the captured original carries the same word 0x87040815 at +0x18: returned
    /// 0x1, 0x4, 0x10, consist 0x800 and 0x40000 plus the 0x87000000 marker bits. The scanner
    /// consults flags for registry entries, which include the cars themselves.</summary>
    public const ulong VehicleWord = 0x87040815;

    /// <summary>The classification word of a speedboard object: the captured restriction
    /// objects (46 of them, all the speedboard class at vtable base+0xDE8320) carry
    /// 0x82002005, i.e. the restriction bit 0x2000 plus 0x4/0x1. The word is the same for
    /// every speedboard, which is why it is a constant rather than an asset lookup.</summary>
    public const ulong SpeedboardWord = 0x2005;
    /// <summary>Original initialized MOTrackside flags, including upperword1.
    /// Repeated captured constructors:28marks/4triggers. Factory4edd68 clears
    /// 0x100000; it does not construct a different native MapObject class.</summary>
    public const ulong ProfileTrackMarkWord=0x0000000182014505;
    public const ulong ProfileTriggerWord=0x0000000182004505;
    /// <summary>Original initialized -3:10124 Track Direction Marker. The source
    /// trackside export groups this asset under "trackmark", but its captured
    /// MOTrackside word lacks the 0x14000 TrackMark predicate. Complete original
    /// constructors and captured instances agree: visual74-ui4/map-flags-ctor-r1/r2.</summary>
    public const ulong TrackDirectionMarkerWord=0x000000018a000405;
    /// <summary>Original initialized MOJunction, both shipped lever assets.
    /// Complete original constructors and47 original captured owners agree:
    /// visual74-ui4/map-flags-ctor-r1/r2. Includes Seeking0x20000.</summary>
    public const ulong JunctionWord=0x0000000982024b05UL;

    private readonly Func<string, IReadOnlyList<string>> assetMeshes;
    private readonly IReadOnlyDictionary<string, float>? bufferSpeeds;
    private readonly bool northbayJunctions;

    /// <param name="assetMeshes">The authored asset table: asset kuid -> mesh file names.
    /// In the game this is <see cref="AuthoredAssetMeshes"/>, read from the map's own
    /// scenery_assembly.json. Returning an empty list means the asset has no meshes; an
    /// unknown asset must throw, not return a default.</param>
    public NativeAuthoredClassification(Func<string, IReadOnlyList<string>> assetMeshes)
        : this(assetMeshes, null) { }

    internal NativeAuthoredClassification(Func<string, IReadOnlyList<string>> assetMeshes,
        IReadOnlyDictionary<string, float>? bufferSpeeds, bool northbayJunctions = false)
    {
        this.assetMeshes = assetMeshes ?? throw new ArgumentNullException(nameof(assetMeshes));
        this.bufferSpeeds = bufferSpeeds;
        this.northbayJunctions = northbayJunctions;
    }

#if TRAINZLAB_SURVEYOR_90S1
    internal NativeAuthoredClassification WithInstalledMeshes98(
        IReadOnlyDictionary<string, IReadOnlyList<string>>? installed, IReadOnlyDictionary<string, float>? installedBuffers)
    {
        if (installed is not { Count: > 0 }) return this;
        var speeds = bufferSpeeds;
        if (installedBuffers is { Count: > 0 })
        {
            var merged = bufferSpeeds is null
                ? new Dictionary<string, float>(StringComparer.Ordinal)
                : new Dictionary<string, float>(bufferSpeeds, StringComparer.Ordinal);
            foreach (var (key, speed) in installedBuffers)
                if (!merged.TryAdd(key, speed) && BitConverter.SingleToUInt32Bits(merged[key]) != BitConverter.SingleToUInt32Bits(speed))
                    throw new InvalidDataException("A placed Classic rail buffer conflicts with the route threshold for " + key);
            speeds = merged;
        }
        return new(kuid => installed.TryGetValue(kuid, out var files) ? files : assetMeshes(kuid), speeds, northbayJunctions);
    }
#endif

    /// <summary>True when the authored asset carries a rail-end mesh - the buffer stop whose
    /// objects are the blocking ones.</summary>
    public bool IsRailEndAsset(string assetKuid)
    {
        ArgumentNullException.ThrowIfNull(assetKuid);
        // ANG1 0x4bcb64 tests tag presence before setting 0x8000.
        if (bufferSpeeds?.ContainsKey(assetKuid) == true) return true;
        var meshes=assetMeshes(assetKuid);
        // Arrays/exact Lists have non-observable indexing. Unknown/custom
        // collection iterators retain their original order/disposal contract.
        if(meshes is string[] || meshes?.GetType()==typeof(List<string>))
        {
            for(int i=0;i<meshes.Count;i++)
                if(meshes[i].StartsWith("rail_end",StringComparison.OrdinalIgnoreCase))return true;
            return false;
        }
        foreach(string mesh in meshes)
            if(mesh.StartsWith("rail_end",StringComparison.OrdinalIgnoreCase))return true;
        return false;
    }

    internal bool HasBufferSpeeds98 => bufferSpeeds is { Count: > 0 };

    internal float? BufferSpeed98(string assetKuid)
        => bufferSpeeds?.TryGetValue(assetKuid, out float speed) == true ? speed : null;

    /// <summary>The classification word for a MOSignal object of the given asset.</summary>
    public ulong ForSignalAsset(string assetKuid)
        => IsRailEndAsset(assetKuid) ? RailEndWord : SignalWord;

    /// <summary>The classification word for a placed trackside object. Only signal-kind
    /// objects are classified here; other map classes have their own words not yet
    /// recovered, and are refused by name.</summary>
    public ulong ForObject(TracksideObject actor)
    {
        ArgumentNullException.ThrowIfNull(actor);
        if (actor.Kind is "signal" or "trackside")
            return ForSignalAsset(actor.AssetKuid) | (actor.SignalTriggerWindow98.HasValue ? 0x4000UL : 0UL);
        if (actor.Kind == "speedboard")
            return SpeedboardWord;
        if(actor.Kind=="trackmark"&&actor.AssetKuid=="-1:6131")return ProfileTrackMarkWord;
        if(actor.Kind=="trackmark"&&actor.Class=="TrackMark"&&actor.AssetKuid=="-3:10124")return TrackDirectionMarkerWord;
        if(actor.Kind=="trigger"&&actor.AssetKuid=="-1:6132")return ProfileTriggerWord;
        if (actor.Kind == "junction" && actor.Class == "Junction" &&
            ((actor.ClassificationAsset922 ?? actor.AssetKuid) is "46415:28155" or "-1:100553" ||
             (northbayJunctions && NorthbayJunctionScene98.SupportsLegacyAsset(actor.AssetKuid))))
            return actor.DetachedJunction ? JunctionWord & ~0x24000UL : JunctionWord;
        throw new NotSupportedException(
            "No recovered classification word for map object kind '" + actor.Kind +
            "' (object " + actor.Id + "). The captured word table covers MOSignal objects; " +
            "do not substitute the signal word.");
    }

    /// <summary>The delegate shape <c>ObjectServices.Flags</c> needs, over a placed-object
    /// table. Missing ids throw from the table.</summary>
    public Func<string, ulong> FlagsFor(
        IReadOnlyDictionary<string, TracksideObject> placed)
    {
        ArgumentNullException.ThrowIfNull(placed);
        return id => placed.TryGetValue(id, out TracksideObject? actor)
            ? ForObject(actor)
            : throw new KeyNotFoundException(
                "No placed map object '" + id + "' to classify.");
    }
}

/// <summary>The authored asset table the classifier reads: asset kuid -> mesh file names,
/// straight from the map's scenery_assembly.json, which the game already loads for its
/// night-mesh pass. This exposes the mesh names so classification can be derived from
/// authored data instead of inferred from a kind.</summary>
public static class AuthoredAssetMeshes
{
    /// <summary>Load the asset mesh table for one map directory. An asset listed without
    /// meshes maps to an empty list; a kuid that is not in the table throws when asked.</summary>
    public static Func<string, IReadOnlyList<string>> Load(string mapDirectory)
    {
        ArgumentException.ThrowIfNullOrEmpty(mapDirectory);
        string path = Path.Combine(mapDirectory, "scenery_assembly.json");
        if (!File.Exists(path))
            throw new FileNotFoundException("Map ships no scenery_assembly.json.", path);
        return LoadVerified98(File.ReadAllBytes(path));
    }

    internal static Func<string, IReadOnlyList<string>> LoadVerified98(byte[] bytes)
    {
        var table = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        using var doc = JsonDocument.Parse(bytes);
        foreach (JsonProperty asset in doc.RootElement.GetProperty("assets").EnumerateObject())
        {
            var meshes = new List<string>();
            if (asset.Value.TryGetProperty("meshes", out var rows) &&
                rows.ValueKind == JsonValueKind.Array)
                foreach (JsonElement row in rows.EnumerateArray())
                    if (row.TryGetProperty("file", out var file) &&
                        file.GetString() is { Length: > 0 } name)
                        meshes.Add(name);
            table[asset.Name] = meshes;
        }
        return kuid => table.TryGetValue(kuid, out IReadOnlyList<string>? meshes)
            ? meshes
            : throw new KeyNotFoundException(
                "Asset '" + kuid + "' is not in the map's authored asset table.");
    }
}
