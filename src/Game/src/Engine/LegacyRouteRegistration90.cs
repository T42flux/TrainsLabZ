using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Historical route-object registration authority, not checkpoint state
/// or a crossing-index projection. Validate every original object before use.</summary>
internal static class LegacyRouteRegistration90
{
    private sealed record Historical(int Index,string Kind,string VmKey,int? Node);
    private static string Hash(string s)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s))).ToLowerInvariant();
    internal static void ValidateAuthority(string map,string original,string registration)
    {
        if(map!="usa-city-and-country"||Hash(original)!="841ba01c129a76fe9162ef2182849e8eacbdf811a6258c345bb04fb2f58f6f08"||
            Hash(registration)!="486c9223224055550f351426443976586ff626fe7fdcea56de16c2e1e9ba46ef")
            throw new InvalidDataException("Historical route-object registration requires its exact archive/source authority.");
    }
    internal static void Validate(InProcessRouteRegistry83 registry,NativeDefaultSignalBindings83 defaults,string original,string registration)
    {
        ValidateAuthority(registry.MapId,original,registration);
        using var metadata=JsonDocument.Parse(registration);
        var saved=metadata.RootElement.GetProperty("objects").Deserialize<Historical[]>(new JsonSerializerOptions{PropertyNameCaseInsensitive=true})
            ??throw new InvalidDataException("Historical route objects are absent.");
        // The old registration reply omits lever.node; its initialized original
        // JunctionBase data DOES retain junction_node. Verify the derived source
        // node against that saved owner, never turn omission into null/default.
        using var snapshot=JsonDocument.Parse(original);
        using var vm=JsonDocument.Parse(snapshot.RootElement.GetProperty("vmStatics").GetString()!);
        var nodes=vm.RootElement.GetProperty("nodes");var leverNodes=new Dictionary<string,int>(StringComparer.Ordinal);
        var seenData=new HashSet<int>();
        foreach(var node in nodes.EnumerateArray())
        {
            if(node.GetProperty("type").GetString()!="GSObject"||!node.GetProperty("fields").TryGetProperty("data",out var reference)||
                reference.ValueKind!=JsonValueKind.Object||!reference.TryGetProperty("ref",out var id)||!seenData.Add(id.GetInt32()))continue;
            var data=nodes[id.GetInt32()];if(data.GetProperty("type").GetString()!="dict")continue;
            string? key=null;int? sourceNode=null;
            foreach(var pair in data.GetProperty("items").EnumerateArray())
            {
                if(pair[0].ValueKind!=JsonValueKind.String)continue;
                if(pair[0].GetString()=="host_key"&&pair[1].ValueKind==JsonValueKind.String)key=pair[1].GetString();
                if(pair[0].GetString()=="junction_node"&&pair[1].ValueKind==JsonValueKind.Number)sourceNode=pair[1].GetInt32();
            }
            if(key is null||!key.StartsWith("route:junction-lever:",StringComparison.Ordinal))continue;
            if(sourceNode is null||leverNodes.TryGetValue(key,out int prior)&&prior!=sourceNode.Value)
                throw new InvalidDataException("Original initialized lever node is missing/ambiguous.");
            leverNodes[key]=sourceNode.Value;
        }
        var actual=registry.Objects;
        if(saved.Length!=175||actual.Count!=175||!saved.Select(s=>s.Index).SequenceEqual(Enumerable.Range(0,175))||
            saved.Select(s=>s.VmKey).Distinct(StringComparer.Ordinal).Count()!=175)
            throw new InvalidDataException("Historical route-object population/order is not complete.");
        for(int i=0;i<saved.Length;i++)
        {
            int? expectedNode=saved[i].Node;
            if(saved[i].Kind=="junction_lever"&&expectedNode is null)
                expectedNode=leverNodes.TryGetValue(saved[i].VmKey,out int initializedNode)?initializedNode:
                    throw new InvalidDataException("Historical lever has no original initialized node.");
            if(actual[i].Index!=saved[i].Index||actual[i].Kind!=saved[i].Kind||actual[i].VmKey!=saved[i].VmKey||actual[i].Node!=expectedNode)
                throw new InvalidDataException("Historical route-object index/source/node differs: "+i);
        }
        var defaultRecords=registry.Signals.Where(defaults.IsExactDefinition88).SelectMany(s=>s.RecordIds).Select(r=>"route:"+r).ToHashSet(StringComparer.Ordinal);
        var generic=actual.Where(o=>o.Kind=="trackside").Select(o=>o.VmKey).ToHashSet(StringComparer.Ordinal);
        if(defaultRecords.Count!=46||generic.Count!=46||!defaultRecords.SetEquals(generic)||
            actual.Count(o=>o.Kind=="crossing")!=34||actual.Count(o=>o.Kind=="junction_lever")!=65||
            actual.Count(o=>o.Kind=="trackmark")!=29||actual.Count(o=>o.Kind=="turntable")!=1)
            throw new InvalidDataException("Historical generic/default source roles or complete crossing/lever/marker/turntable population differ.");
    }
}
