using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Immutable logical GS class provenance from the actual registered
/// source owners. Native classification bits remain a separate unchanged domain.</summary>
internal sealed class NativeSignalQueryLogicalClass92
{
    private readonly IReadOnlyDictionary<string,string> classes;
    private NativeSignalQueryLogicalClass92(Dictionary<string,string> value)=>classes=value;
    private sealed record SourceRow(string Id, string? Kuid, string? Kind, string? Class, string? Library);
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<InProcessRouteRegistry83,
        Dictionary<string, SourceRow>> PreparedRows = new();

    private static SourceRow ReadRow(JsonElement row)
    {
        string? Property(JsonElement value, string name) => value.ValueKind == JsonValueKind.Object &&
            value.TryGetProperty(name, out var field) && field.ValueKind == JsonValueKind.String ? field.GetString() : null;
        return new(row.GetProperty("id").GetString()!,
            row.TryGetProperty("asset", out var asset) ? Property(asset, "kuid") : null,
            Property(row, "kind"), Property(row, "class"),
            row.TryGetProperty("script", out var script) ? Property(script, "library") : null);
    }

    private static Dictionary<string, SourceRow> ReadRows(string mapDirectory, InProcessRouteRegistry83 registry)
    {
        byte[] raw = File.ReadAllBytes(Path.Combine(mapDirectory, "trackside_scripts.json"));
        string hash = Convert.ToHexString(SHA256.HashData(raw)).ToLowerInvariant();
        if (!registry.SourceHashes.TryGetValue("trackside_scripts.json", out string? expected) || hash != expected)
            throw new InvalidDataException("Query GS classes have another immutable source owner.");
        using var source = JsonDocument.Parse(raw);
        return source.RootElement.GetProperty("objects").EnumerateArray().Select(ReadRow)
            .ToDictionary(row => row.Id, StringComparer.Ordinal);
    }

    internal static void PrepareRows97f11(string mapDirectory, InProcessRouteRegistry83 registry)
    {
        if (Environment.GetEnvironmentVariable("TRAINZLAB_PREPARE_SOURCE_ROWS97F11") == "0") return;
        using var timing = new LoadTiming("prepared logical signal rows");
        _ = PreparedRows.GetValue(registry, key => ReadRows(mapDirectory, key));
    }

    internal static NativeSignalQueryLogicalClass92 Create(string mapDirectory,InProcessRouteRegistry83 registry,
        IReadOnlyList<GslSignalInfo> signals,IReadOnlyList<GslRouteObject> objects,NativeDefaultSignalBindings83 defaults)
    {
        var rows = PreparedRows.TryGetValue(registry, out var prepared)
            ? new Dictionary<string, SourceRow>(prepared, StringComparer.Ordinal) : ReadRows(mapDirectory, registry);
        // Apply the same authenticated retirement proof as the physical
        // registry, on a copy of the immutable startup rows.
        var current = registry.EffectiveTrackInput53;
        var editedScenery = current?.Assets93.NativeRemainingPlan93?.Scenery;
        if (editedScenery is not null)
            foreach (string retired in rows.Keys.Where(editedScenery.WasTracksideAliasRetired98).ToArray())
                rows.Remove(retired);
        using JsonDocument? effective = editedScenery is not null
            ? JsonDocument.Parse(editedScenery.Document("trackside_scripts.json"))
            : current?.NativeCompletion93 is { } native ? JsonDocument.Parse(native.Junctions.TracksideJson) : null;
        if (effective is not null)
            foreach (var row in effective.RootElement.GetProperty("objects").EnumerateArray())
            {
                string id = row.GetProperty("id").GetString()!;
                if (id.Contains(":native:", StringComparison.Ordinal)) rows.TryAdd(id, ReadRow(row));
            }
        var definitions=registry.Signals.ToDictionary(s=>s.Index);
        var result=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var signal in signals)
        {
            if(!definitions.TryGetValue(signal.Index,out var definition)||definition.Kuid!=signal.Kuid||
                !definition.RecordIds.SequenceEqual(signal.RecordIds,StringComparer.Ordinal))
                throw new InvalidDataException("Query Signal class has no exact bound source actor.");
            bool typedDefault=defaults.Owns(signal);
            foreach(string key in signal.RecordIds)
            {
                if(!rows.TryGetValue(key,out var row)||row.Kuid!=signal.Kuid)
                    throw new InvalidDataException("Query Signal alias has another actual source object.");
                string? kind=row.Kind,logical=row.Class;
                if(!(kind=="signal"&&logical=="Signal")&&!(typedDefault&&kind=="trackside"&&logical=="Trackside"))
                    throw new InvalidDataException("Only an exact registered Signal or independently typed default owner supplies GS Signal.");
                if(!result.TryAdd(key,"Signal"))throw new InvalidDataException("Query alias belongs to multiple Signal actors.");
            }
        }
        if(objects.Count!=registry.Objects.Count)throw new InvalidDataException("Query object class source population differs.");
        foreach(var obj in objects)
        {
            if(obj.Index<0||obj.Index>=registry.Objects.Count)throw new InvalidDataException("Query object source index is foreign.");
            var definition=registry.Objects[obj.Index];
            if(definition.VmKey!=obj.VmKey||definition.Kind!=obj.Kind||definition.Kuid!=obj.Kuid)
                throw new InvalidDataException("Query object class differs from its bound canonical source.");
            if(obj.Kind!="trackside")continue;
            if(!obj.VmKey.StartsWith("route:",StringComparison.Ordinal)||!rows.TryGetValue(obj.VmKey[6..],out var row)||
                row.Kind!="trackside"||row.Class!="Trackside"||
                row.Library!="trackside.gsl"||
                row.Kuid!=obj.Kuid||!result.TryAdd(obj.VmKey[6..],"Trackside"))
                throw new InvalidDataException("Query Trackside class is missing, conflicting or not its actual registered source owner.");
        }
        foreach(var row in rows.Values.Where(r=>r.Kind=="signal"))
            if(!result.TryGetValue(row.Id,out string? cls)||cls!="Signal")
                throw new InvalidDataException("A real source Signal has no registered query actor; do not downgrade it to Trackside.");
        return new(result);
    }
    internal string Classify(string key,ulong nativeFlags)
    {
        if(classes.TryGetValue(key,out string? logical))
        {
            if(logical=="Signal"&&(nativeFlags&0x1000)==0)throw new InvalidDataException("Registered Signal has no actual native Signal header.");
            return logical;
        }
        // Unknown physical Signal remains Signal: the unchanged actor lookup
        // must refuse it. Never silently skip/downgrade a foreign/missing actor.
        return HeaderClass(nativeFlags);
    }
    internal static string HeaderClass(ulong flags)=>(flags&0x1000)!=0?"Signal":
        (flags&0x14000)==0x14000?"TrackMark":(flags&0x4000)!=0?"Trigger":"Trackside";
}
