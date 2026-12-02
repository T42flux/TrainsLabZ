using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Typed original MOSignal default owners, joined to exact source aliases.
/// This is source/class admission metadata, not lamp/aspect/mode inference.</summary>
public sealed class NativeDefaultSignalBindings83
{
    public const string ManifestSha256="4a20d29055781a82a4f1e34bf7c247ab0228256c82eec07f87eee3e62eecc73f";
    public const string NativeSha256="c4f0d3215ef3c10fd2ee817b425ff8403793fe24b59e8b764091ba8d14527a66";
    private sealed record Source(string Kuid,string[] Records,uint RecordId,int RecordOffset);
    private readonly Dictionary<string,Source> byAlias=new(StringComparer.Ordinal);
    private readonly HashSet<string> assets=new(StringComparer.Ordinal);
    private Dictionary<GslSignalInfo,Source> bound=new(ReferenceEqualityComparer.Instance);
    private NativeDefaultSignalBindings83() { }
    private static string Sha(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    public static NativeDefaultSignalBindings83 Load(string mapDirectory) =>
        PreparedGeometry97f11.ReadDefaultSignals(mapDirectory, LoadCore97f11);

    private static NativeDefaultSignalBindings83 LoadCore97f11(string mapDirectory)
    {
        mapDirectory=Path.GetFullPath(mapDirectory);
        string mapId=Path.GetFileName(Path.TrimEndingDirectorySeparator(mapDirectory));
        string assetsDirectory=Path.GetFullPath(Path.Combine(mapDirectory,"..",".."));
        var signalSource=NativeRouteContent111.SignalSource(mapId,mapDirectory);
        byte[] raw=File.ReadAllBytes(Path.Combine(assetsDirectory,"backend",signalSource.File));
        if(Sha(raw)!=signalSource.Sha256)throw new InvalidDataException("Default Signal typed source manifest differs.");
        using var document=JsonDocument.Parse(raw);var root=document.RootElement;
        if(root.GetProperty("schema").GetString()!="original-default-signal-admission83/1"||
            root.GetProperty("originalNativeSha256").GetString()!=NativeSha256)
            throw new InvalidDataException("Default Signal source ABI differs.");
        var selector=root.GetProperty("originalSelector");
        if(selector.GetProperty("address").GetString()!="0x367d04"||
            selector.GetProperty("owner").GetString()!="MOSignalSpec virtual18"||
            selector.GetProperty("library").GetString()!="signal.gsl"||
            selector.GetProperty("className").GetString()!="Signal"||
            selector.GetProperty("noLampOrModeInference").ValueKind!=JsonValueKind.True)
            throw new InvalidDataException("Default Signal original typed selector is absent.");
        foreach(string name in new[]{"trackside_scripts.json","source_scenery.json","source_attachments.json"})
        {
            string key="assets/maps/"+mapId+"/"+name;
            if(!root.GetProperty("sourceInputs").TryGetProperty(key,out var fingerprint)||
                Sha(File.ReadAllBytes(Path.Combine(mapDirectory,name)))!=fingerprint.GetString())
                throw new InvalidDataException("Default Signal typed map provenance differs: "+name);
        }
        var result=new NativeDefaultSignalBindings83();
        foreach(var entry in root.GetProperty("assets").EnumerateObject())
        {
            var asset=entry.Value;var config=asset.GetProperty("originalConfig");var script=asset.GetProperty("scriptDefault");
            if(asset.GetProperty("nativeSpecType").GetString()!="MOSignalSpec"||config.GetProperty("kind").GetString()!="mosignal"||
                config.TryGetProperty("script",out _)||config.TryGetProperty("class",out _)||
                script.GetProperty("library").GetString()!="signal.gsl"||script.GetProperty("className").GetString()!="Signal"||
                script.GetProperty("libId").GetString()!="50538d7025ecad98"||
                script.GetProperty("compiledSha256").GetString()!="240361e544666d222e7696e5157d0ce457c8349e5ae2115b14e827896090d166")
                throw new InvalidDataException("Default Signal source asset/class provenance differs: "+entry.Name);
            result.assets.Add(entry.Name);
        }
        using var sourceDocument=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(mapDirectory,"trackside_scripts.json")));
        var route=sourceDocument.RootElement.GetProperty("objects").EnumerateArray().ToDictionary(r=>r.GetProperty("id").GetString()!,StringComparer.Ordinal);
        foreach(var entry in root.GetProperty("instances").GetProperty(mapId).EnumerateObject())
        {
            var row=entry.Value;string kuid=row.GetProperty("kuid").GetString()!;
            string[] aliases=row.GetProperty("scriptRecordIds").EnumerateArray().Select(v=>v.GetString()!).ToArray();
            if(!result.assets.Contains(kuid)||aliases.Length==0||aliases.Distinct(StringComparer.Ordinal).Count()!=aliases.Length||
                !aliases.All(route.ContainsKey)||!ClassicSignalAliases98.Matches(mapId,row,aliases.Select(alias=>route[alias]).ToArray()))
                throw new InvalidDataException("Default Signal source owner aliases differ.");
            var definition=new Source(kuid,aliases,row.GetProperty("recordId").GetUInt32(),row.GetProperty("recordOffset").GetInt32());
            foreach(string alias in aliases)
            {
                if(!route.TryGetValue(alias,out var actor)||actor.GetProperty("asset").GetProperty("kuid").GetString()!=kuid||
                    actor.GetProperty("asset").GetProperty("asset_kind").GetString()!="mosignal"||
                    actor.GetProperty("kind").GetString()!="trackside"||actor.GetProperty("class").GetString()!="Trackside"||
                    actor.GetProperty("script").GetProperty("library").GetString()!="trackside.gsl"||
                    !result.byAlias.TryAdd(alias,definition))
                    throw new InvalidDataException("Default Signal source alias/class ownership differs: "+alias);
            }
        }
        return result;
    }

    /// <summary>Atomic registration join; historical subsets/v1 retain their population.
    /// Missing/foreign/partial/combined aliases cannot become a typed enabled454 owner.</summary>
    public void Bind(IReadOnlyList<GslSignalInfo> infos) => Bind(infos, null);

    internal void Bind(IReadOnlyList<GslSignalInfo> infos, NativeObsSceneProjection93? edited)
    {
        var next=new Dictionary<GslSignalInfo,Source>(ReferenceEqualityComparer.Instance);
        var sources=new HashSet<Source>();var indices=new HashSet<int>();
        foreach(var info in infos)
        {
            if(info is null||info.Index<0||!indices.Add(info.Index))throw new InvalidDataException("Duplicate or invalid Signal registration index.");
#if TRAINZLAB_SURVEYOR_90S1
            if (edited is not null && info.RecordIds.Count == 1 &&
                edited.FreshDwarfSignalAliases98.Contains(info.RecordIds[0]))
            {
                string alias = info.RecordIds[0];
                if (!edited.ActorAliases.TryGetValue("route:" + alias, out var key) ||
                    !edited.Actors.TryGetValue(key, out var actor) || actor.DormantTrackside98 ||
                    !FreshDwarfSignals98.Supports(actor.Actor) ||
                    NativeDomainBytes93.Kuid(actor.Actor.Resource) != info.Kuid)
                    throw new InvalidDataException("Default Signal registration differs from the fresh dwarf OBS owner: " + alias);
                next.Add(info, new(info.Kuid, new[] { alias }, key.Id, actor.Actor.IdOffset + 4));
                continue;
            }
#endif
            if(!assets.Contains(info.Kuid))continue;
            if(info.RecordIds.Count==0||!byAlias.TryGetValue(info.RecordIds[0],out var source)||source.Kuid!=info.Kuid||
                !source.Records.SequenceEqual(info.RecordIds,StringComparer.Ordinal)||!sources.Add(source))
                throw new InvalidDataException("Signal registration has no exact original default owner: "+info.Kuid);
            next.Add(info,source);
        }
        bound=next;
    }
    internal IEnumerable<(string Alias, uint Actor)> OriginalAliases98() =>
        byAlias.Select(pair => (pair.Key, pair.Value.RecordId));

    internal bool IsExactDefinition88(InProcessRouteRegistry83.Signal info)=>info.RecordIds.Count>0&&
        byAlias.TryGetValue(info.RecordIds[0],out var original)&&original.Kuid==info.Kuid&&
        original.Records.SequenceEqual(info.RecordIds,StringComparer.Ordinal);
    public bool Owns(GslSignalInfo info)=>bound.TryGetValue(info,out var source)&&
        info.Kuid==source.Kuid&&source.Records.SequenceEqual(info.RecordIds,StringComparer.Ordinal);
}
