using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>One original complete MOJunction (or an unattached JunctionBase),
/// with the legacy fitted-node view retained as an alias. A source scenery
/// record ID is not a ScriptObject registry ID.</summary>
public sealed record NativeJunctionScriptDefinition(uint Knot,int Vertex,
    string CanonicalKey,string NodeKey,NativeJunctionLeverSource? Lever)
{
    /// <summary>Port topology adapter only: an authored branching knot has no
    /// placed MOJunction. It has branch/permit control but no invented scenery
    /// object, map position, trackside classification or primary trigger.</summary>
    public bool TopologyOnly922 {get;init;}
}

public sealed record NativeJunctionLeverSource(uint RecordId,int RecordOffset,
    string Kuid,uint Handle,uint DistanceWord,bool Forward,IReadOnlyList<string> ActorKeys);

/// <summary>Exact source attachment join for the script and native junction
/// owners. The reviewed placement-order producer in NativeMapNameSource joins
/// legacy lever keys to original scenery records. The saved native coordinate
/// then selects its endpoint through original5ee6f4. No name or world-distance
/// search associates a lever with a junction.</summary>
public sealed partial class NativeJunctionScriptSources
{
    public IReadOnlyList<NativeJunctionScriptDefinition> Definitions {get;}
    public IReadOnlyDictionary<string,string> SourceHashes {get;}
    public IReadOnlyDictionary<string,string>? EffectiveDocumentHashes93 {get;private set;}
    public static NativeJunctionScriptSources Load(TrainzLab.Assets.SceneAssets assets,NativeJunctionController controller)
    {
        if(assets.NativeRemainingPlan93 is null)return Load(NativeEffectiveMetadata93.DirectoryFor(assets),controller);
        var plan=NativeEffectiveMetadata93.Require(assets);var names=NativeMapNameSource.Load(assets);
        var result=FromEditedDomains93(plan,controller,names);result.EffectiveDocumentHashes93=plan.Scenery.DocumentHashes;return result;
    }

    private NativeJunctionScriptSources(IReadOnlyList<NativeJunctionScriptDefinition> definitions,
        IReadOnlyDictionary<string,string> sourceHashes)
    {Definitions=definitions;SourceHashes=sourceHashes;}

    public static NativeJunctionScriptSources Load(string mapDirectory,NativeJunctionController controller)
    {
        ArgumentException.ThrowIfNullOrEmpty(mapDirectory);
        ArgumentNullException.ThrowIfNull(controller);
        var names=NativeMapNameSource.Load(mapDirectory);
        JsonDocument Read(string file)
        {
            byte[] bytes=File.ReadAllBytes(Path.Combine(mapDirectory,file));
            string sha=Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            if(!names.SourceHashes.TryGetValue(file,out string? expected)||sha!=expected)
                throw new InvalidDataException("Junction source changed after its original record join: "+file);
            return JsonDocument.Parse(bytes);
        }
        using var scenery=Read("source_scenery.json");
        using var attachments=Read("source_attachments.json");
        var records=scenery.RootElement.GetProperty("records").EnumerateArray()
            .ToDictionary(r=>r.GetProperty("recordOffset").GetInt32());
        var aliases=names.Actors.Where(p=>p.Value.Family==NativeMapNameFamily.Junction)
            .GroupBy(p=>p.Value.Identity).ToDictionary(g=>g.Key,g=>g.Select(p=>p.Key).Order(StringComparer.Ordinal).ToArray());
        var vertices=new Dictionary<uint,int>();
        foreach(int vertex in controller.MappedVertices)
        {
            if(!controller.TryGetPointControl(vertex,out var point,out string reason))
                throw new InvalidDataException("Junction source has no native point control: "+reason);
            if(!vertices.TryAdd(point.Knot,vertex))
                throw new InvalidDataException("Original junction knot has multiple fitted node views.");
        }
        var levers=new Dictionary<uint,NativeJunctionLeverSource>();
        var detached=new List<NativeJunctionScriptDefinition>();
        var seenRecords=new HashSet<uint>();
        foreach(var row in attachments.RootElement.GetProperty("instances").EnumerateArray())
        {
            if(row.GetProperty("tag").GetString()!="bOnj")continue;
            int offset=row.GetProperty("recordOffset").GetInt32();
            if(!records.TryGetValue(offset,out var source)||source.GetProperty("tag").GetString()!="bOnj"||
                source.GetProperty("kuid").GetString()!=row.GetProperty("kuid").GetString())
                throw new InvalidDataException("Junction attachment does not belong to its original scenery record.");
            uint recordId=source.GetProperty("recordId").GetUInt32();
            if(!seenRecords.Add(recordId)||!aliases.TryGetValue(recordId,out var actorKeys)||actorKeys.Length==0)
                throw new InvalidDataException("Original junction lever has no unique retained script attachment.");
            uint handle=row.GetProperty("resolvedHandle").GetUInt32();
            float distance=row.GetProperty("resolvedDistance").GetSingle();
            bool forward=row.GetProperty("resolvedForward").GetBoolean();
            if(!controller.TryResolveLeverKnot(handle,distance,forward,out uint knot)||!vertices.ContainsKey(knot))
                throw new InvalidDataException("Original junction lever coordinate has no admitted source knot: "+recordId);
            var lever=new NativeJunctionLeverSource(recordId,offset,row.GetProperty("kuid").GetString()!,handle,
                BitConverter.SingleToUInt32Bits(distance),forward,actorKeys);
            // Original3639b0: another owner's occupied knot clears
            // THIS +3c/+44 reference while preserving its own object/identity.
            // Serialized source order keeps the first accepted attachment.
            if(!levers.TryAdd(knot,lever))
                detached.Add(new(uint.MaxValue,-1,actorKeys[0],"",lever));
        }
        if(!seenRecords.SetEquals(aliases.Keys))
            throw new InvalidDataException("Legacy junction script aliases contain a foreign original scenery record.");
        var result=new List<NativeJunctionScriptDefinition>();
        var nodeKeys=new HashSet<string>(StringComparer.Ordinal);
        foreach(var record in controller.Records)
        {
            if(!vertices.TryGetValue(record.Knot,out int vertex)||record.JunctionNode!=vertex)
                throw new InvalidDataException("Legacy junction node differs from its verified source/fitted node owner.");
            string nodeKey="junction:"+record.JunctionNode;
            if(!nodeKeys.Add(nodeKey))throw new InvalidDataException("Duplicate legacy junction node alias.");
            var lever=levers.GetValueOrDefault(record.Knot);
            result.Add(new(record.Knot,vertex,lever?.ActorKeys[0]??nodeKey,nodeKey,lever){TopologyOnly922=lever is null});
        }
        if(result.Select(r=>r.Knot).Distinct().Count()!=result.Count||levers.Keys.Except(result.Select(r=>r.Knot)).Any())
            throw new InvalidDataException("Original junction script definitions omit or repeat a source knot.");
        result.AddRange(detached);
        return new(result,names.SourceHashes);
    }
}
