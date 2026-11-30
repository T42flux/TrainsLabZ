using System.Text.Json;
using System.Text.Json.Nodes;
using System.Security.Cryptography;
using System.Text;

namespace TrainzLab.Engine;

/// <summary>Finite source-authorized NEW-owner allocation at this one known
/// legacy acceptance boundary. Not a general monotone-ceiling exception.</summary>
internal static class LegacyGraphIdentityDelta87
{
    internal enum Stage { GraphConstructed, SourceOwnersAttached }
    internal sealed record MapActor(string Key,string Kuid,string ClassName,NativeSpatialPosition Pose,uint Identity);
    internal sealed record Allocation(uint Identity,string Kind,string Key);
    internal sealed record Receipt(string Policy,string OriginalSnapshotSha256,uint OriginalCeiling,uint GraphCeiling,uint AcceptedCeiling,
        int OriginalMapRows,string GraphLedgerSha256,Allocation[] Allocations);
    internal const string Policy="legacy-v2/source-owned-identity-admission/1";
    internal const string OriginalSnapshotSha256="841ba01c129a76fe9162ef2182849e8eacbdf811a6258c345bb04fb2f58f6f08";
    internal const uint OriginalCeiling=2031;
    internal const string IndustrySha256="8522f2ba61d0a9ffc29682800564607484f673f53d2a4935b11f892bca117ce6";
    internal static readonly IReadOnlyDictionary<string,string> SourceHashes=new Dictionary<string,string>(StringComparer.Ordinal)
    {
        ["source_attachments.json"]="9799369939c086cd7eb9ff2b62aac3a3be9818feeb079c0f1a903c50b4857c0c",
        ["trackside_scripts.json"]="8d1e3a8fc18ded2de2bd789bb6480712e2a95f0221e8d784b5fb17c7ec8f89db",
        ["source_scenery.json"]="a4a3a59bf84469ef47ebeb5a64bc6d9aa7e4e124fae33b1225bfab2cd82f64e2",
        ["special_records.json"]="c709d1ca7dbe2f8637e1b22bbe2e227f8b23509f44815a83176478dd0e83c7df",
    };
    private static readonly JsonSerializerOptions Json=new(CompiledCheckpointValues83.Json){PropertyNamingPolicy=JsonNamingPolicy.CamelCase};
    private static string Hash(string text)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
    internal static Receipt Validate(string originalNativeJson,string actualNativeJson,
        NativeTrackGraphContext.State actualGraph,IReadOnlyList<NativeJunctionScriptDefinition> sourceDefinitions,
        IReadOnlyDictionary<string,string> sourceHashes,IReadOnlyList<MapActor> newMapActors,uint actualPoolCeiling,Stage stage)
    {
        using var original=JsonDocument.Parse(originalNativeJson);using var candidate=JsonDocument.Parse(actualNativeJson);
        var old=original.RootElement;var current=candidate.RootElement;
        var oldWorld=old.GetProperty("world");var currentWorld=current.GetProperty("world");
        if(old.GetProperty("identityCeiling").GetUInt32()!=OriginalCeiling||oldWorld.GetProperty("identityCeiling").GetUInt32()!=OriginalCeiling||
            oldWorld.TryGetProperty("trackGraph",out _)||oldWorld.GetProperty("sourceScriptRouter").ValueKind!=JsonValueKind.Object)
            throw new InvalidDataException("Identity admission requires the exact old absent-graph/present-router/2031 reservation boundary.");
        if(sourceHashes.Count!=SourceHashes.Count||SourceHashes.Any(p=>!sourceHashes.TryGetValue(p.Key,out string? value)||value!=p.Value)||
            actualGraph.JunctionSourceHashes is not{}capturedHashes||capturedHashes.Count!=SourceHashes.Count||
            SourceHashes.Any(p=>!capturedHashes.TryGetValue(p.Key,out string? value)||value!=p.Value))
            throw new InvalidDataException("Graph identity admission has another original source revision.");
        if(sourceDefinitions.Count!=65||sourceDefinitions.Select(s=>s.CanonicalKey).Distinct(StringComparer.Ordinal).Count()!=65||
            sourceDefinitions.Any(s=>s.Lever is null)||actualGraph.Version!=1||actualGraph.WorldIdentity!=OriginalCeiling||
            actualGraph.Junctions is not{}junctions||junctions.Count!=65||actualGraph.Lines.Count!=0||actualGraph.ReleasedPermits.Count!=0||
            actualGraph.Contacts.Any(c=>c.Entries.Count!=0))
            throw new InvalidDataException("Admission is only the actual fresh world+65 source-junction pairs, without line/permit/contact work.");
        var allocations=new List<Allocation>{new(OriginalCeiling,"new-world-script","native-world:"+OriginalCeiling)};
        uint next=checked(OriginalCeiling+1);
        for(int i=0;i<sourceDefinitions.Count;i++)
        {
            var expected=sourceDefinitions[i];var actual=junctions[i];
            if(JsonSerializer.Serialize(actual.Source,Json)!=JsonSerializer.Serialize(expected,Json)||
                actual.Identity!=next||actual.RecordIdentity!=checked(next+1)||actual.Permits.Count!=0)
                throw new InvalidDataException("New Junction/script-record allocation differs from the actual canonical source constructor order: "+expected.CanonicalKey);
            allocations.Add(new(next++,"new-junction-script",expected.CanonicalKey));
            allocations.Add(new(next++,"new-junction-record",expected.CanonicalKey));
        }
        uint graphCeiling=next;
        var oldRows=oldWorld.GetProperty("objectIdentities").EnumerateObject().ToDictionary(p=>p.Name,p=>p.Value.GetUInt32(),StringComparer.Ordinal);
        var rows=currentWorld.GetProperty("objectIdentities").EnumerateObject().ToDictionary(p=>p.Name,p=>p.Value.GetUInt32(),StringComparer.Ordinal);
        if(oldRows.Count!=307||oldRows.Values.Any(id=>id==0||id>=OriginalCeiling)||oldRows.Values.Distinct().Count()!=oldRows.Count||
            oldRows.Any(p=>!rows.TryGetValue(p.Key,out uint id)||id!=p.Value))
            throw new InvalidDataException("Every original physical identity and reservation must remain exact.");
        int expectedActors=stage==Stage.GraphConstructed?0:2;
        if(!Enum.IsDefined(stage)||newMapActors.Count!=expectedActors||rows.Count!=oldRows.Count+expectedActors)
            throw new InvalidDataException("Unaccounted physical identity rows or unknown admission stage.");
        foreach(var actor in newMapActors.OrderBy(a=>a.Key,StringComparer.Ordinal))
        {
            bool source=actor.Key=="59823"&&actor.Kuid=="86311:45052"&&actor.ClassName=="PowerStation"||
                actor.Key=="6614"&&actor.Kuid=="-19:10165"&&actor.ClassName=="MultipleIndustryNew";
            uint[] pose=actor.Key=="59823"?new uint[]{0xc4a0f139,0xc3d66114,0x410cccc7}:new uint[]{0xc510c3ef,0x44192cd7,0x42788f5c};
            if(!source||actor.Pose.SectorX!=0||actor.Pose.SectorY!=0||
                !new[]{BitConverter.SingleToUInt32Bits(actor.Pose.X),BitConverter.SingleToUInt32Bits(actor.Pose.Y),BitConverter.SingleToUInt32Bits(actor.Pose.Z)}.SequenceEqual(pose)||
                oldRows.ContainsKey(actor.Key)||!rows.TryGetValue(actor.Key,out uint id)||id!=next||actor.Identity!=next)
                throw new InvalidDataException("NEW industry identity must be the exact source-owned next allocation, never a borrowed physical alias.");
            allocations.Add(new(next++,"new-industry-map-object",actor.Key));
        }
        if(actualPoolCeiling!=next||current.GetProperty("identityCeiling").GetUInt32()!=next||currentWorld.GetProperty("identityCeiling").GetUInt32()!=next||
            allocations.Select(a=>a.Identity).Distinct().Count()!=allocations.Count||
            !allocations.Select(a=>a.Identity).SequenceEqual(Enumerable.Range(0,allocations.Count).Select(i=>checked(OriginalCeiling+(uint)i))))
            throw new InvalidDataException("Allocator growth is not bijective with the exact contiguous source-owned ledger; no unexplained allocation is permitted.");
        var serializedGraph=currentWorld.GetProperty("trackGraph").Deserialize<NativeTrackGraphContext.State>(Json)
            ??throw new InvalidDataException("Actual admitted native graph is absent.");
        NativeTrackGraphCheckpoint83.Validate(NativeTrackGraphCheckpoint83.Capture(actualGraph),serializedGraph);
        // Only after the complete source/allocator bijection is proven, compare
        // every OLD field with the unchanged strict validator. The comparison
        // copy rebases JUST the two ceiling scalars; original bytes and the real
        // admitted native packet are never modified or default-filled.
        var comparison=JsonNode.Parse(actualNativeJson)!.AsObject();
        comparison["identityCeiling"]=OriginalCeiling;comparison["world"]!["identityCeiling"]=OriginalCeiling;
        LegacyNativeBoundaryValidation83.Validate(originalNativeJson,comparison.ToJsonString());
        return new(Policy,OriginalSnapshotSha256,OriginalCeiling,graphCeiling,next,oldRows.Count,
            Hash(JsonSerializer.Serialize(NativeTrackGraphCheckpoint83.Capture(actualGraph),Json)),allocations.ToArray());
    }
}
