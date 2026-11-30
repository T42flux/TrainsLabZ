using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Read-only reciprocity ledger for actual native graph actor identities,
/// exact source line/junction definitions and retained Permit wrappers. The outer
/// native snapshot remains the sole mutable graph owner.</summary>
public static class NativeTrackGraphCheckpoint83
{
    public const string Schema="direct-native-track-graph83/1";
    internal static readonly JsonSerializerOptions Json=new(){PropertyNamingPolicy=JsonNamingPolicy.CamelCase,PropertyNameCaseInsensitive=true};
    public sealed record Line(string Key,uint Identity,uint RecordIdentity,uint StartHandle,uint Category,
        uint[] Handles,byte[] Directions,uint LengthWord,uint Permissions);
    public sealed record Junction(string Key,uint Identity,uint RecordIdentity,NativeJunctionScriptDefinition Source,
        byte? Enabled,sbyte? Pending,int? Direction,uint Permissions);
    public sealed record Permit(string Key,uint Identity,uint Owner,uint Permissions,int State,uint? Track);
    public sealed record Ledger(bool Present,uint WorldIdentity,Line[] Lines,Junction[]? Junctions,
        SortedDictionary<string,string>? JunctionSourceHashes,Permit[] Permits);

    public static Ledger Capture(NativeTrackGraphContext.State? state)
    {
        if(state is null)return new(false,0,[],null,null,[]);
        var lines=state.Lines.Select(l=>new Line("native-track:"+l.Identity,l.Identity,l.RecordIdentity,l.StartHandle,l.Category,
            l.Handles.ToArray(),l.Directions.ToArray(),l.LengthWord,l.Permissions)).OrderBy(l=>l.Identity).ToArray();
        var junctions=state.Junctions?.Select(j=>new Junction(j.Source.CanonicalKey,j.Identity,j.RecordIdentity,j.Source,
            j.Enabled,j.Pending,j.Direction,j.Permissions)).OrderBy(j=>j.Identity).ToArray();
        var permits=state.Lines.SelectMany(l=>l.Permits.Select(p=>(p,track:(uint?)l.Identity)))
            .Concat((state.Junctions??[]).SelectMany(j=>j.Permits.Select(p=>(p,track:(uint?)j.Identity))))
            .Concat(state.ReleasedPermits.Select(p=>(p,track:(uint?)null)))
            .Select(row=>new Permit("native-permit:"+row.p.Identity,row.p.Identity,row.p.Owner,row.p.Permissions,row.p.State,row.track))
            .OrderBy(p=>p.Identity).ToArray();
        return new(true,state.WorldIdentity,lines,junctions,state.JunctionSourceHashes is{}hashes?
            new(hashes,StringComparer.Ordinal):null,permits);
    }

    public static void Validate(Ledger saved,NativeTrackGraphContext.State? native)
    {
        if(saved is null||saved.Lines is null||saved.Permits is null||saved.Lines.Length>65536||saved.Permits.Length>262144||
            saved.Junctions?.Length>65536||saved.JunctionSourceHashes?.Count>4096)
            throw new InvalidDataException("Compiled native graph ledger exceeds its exact owner bounds.");
        // Typed canonical serialization compares every admitted component, including
        // source aliases and released Permit ownership, with stable actor ordering.
        // It is not an interpreter-shaped stand-in or a second mutable graph.
        var expected=Capture(native);
        if(JsonSerializer.Serialize(saved,Json)!=JsonSerializer.Serialize(expected,Json))
            throw new InvalidDataException("Compiled native graph actor/source/permit ledger differs from the actual saved native owners.");
    }
}
