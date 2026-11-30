using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Reconstruct the declared historical HOST registration before native
/// scheduling. Never filter a native capture or fabricate missing scheduler state.</summary>
internal static class LegacySignalRegistration88
{
    internal const string SnapshotSha256="841ba01c129a76fe9162ef2182849e8eacbdf811a6258c345bb04fb2f58f6f08";
    internal const string RegistrationSha256="486c9223224055550f351426443976586ff626fe7fdcea56de16c2e1e9ba46ef";
    private sealed record Historical(int Index,string Kuid,string[] Records,string HostKey);
    private static readonly JsonSerializerOptions Json=new(CompiledCheckpointValues83.Json){PropertyNamingPolicy=JsonNamingPolicy.CamelCase};
    private static string Hash(string value)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    internal static IReadOnlyList<InProcessRouteRegistry83.Signal> Select(string map,
        IReadOnlyList<InProcessRouteRegistry83.Signal> actualDefinitions,NativeDefaultSignalBindings83 actualDefaults,
        string exactOriginal,string exactRegistration)
    {
        if(map!="usa-city-and-country"||Hash(exactOriginal)!=SnapshotSha256||Hash(exactRegistration)!=RegistrationSha256)
            throw new InvalidDataException("Historical signal scope needs the exact original archive/registration authority.");
        using var archive=JsonDocument.Parse(exactOriginal);using var registration=JsonDocument.Parse(exactRegistration);
        var historical=registration.RootElement.GetProperty("signals").Deserialize<Historical[]>(Json)
            ??throw new InvalidDataException("Historical signal registration is absent.");
        var native=archive.RootElement.GetProperty("native");
        var rows=native.GetProperty("signals").Deserialize<SnapshotNativeSignal[]>(Json)
            ??throw new InvalidDataException("Original native scheduler rows are absent.");
        var identities=native.GetProperty("world").GetProperty("objectIdentities").EnumerateObject()
            .ToDictionary(p=>p.Name,p=>p.Value.GetUInt32(),StringComparer.Ordinal);
        if(historical.Length!=62||actualDefinitions.Count!=85||rows.Length!=181||
            !actualDefinitions.Select(s=>s.Index).SequenceEqual(Enumerable.Range(0,85))||
            !historical.Select(s=>s.Index).SequenceEqual(Enumerable.Range(0,62)))
            throw new InvalidDataException("Historical/current signal producer population differs from its exact source contract.");
        var current=actualDefinitions.ToDictionary(s=>s.Index);var selected=new List<InProcessRouteRegistry83.Signal>();
        var records=new HashSet<string>(StringComparer.Ordinal);int ordinal=0;
        string State(SnapshotNativeSignal s)=>JsonSerializer.Serialize(new{s.Flags,s.Pending,s.PendingKind,
            elapsedWord=BitConverter.SingleToUInt32Bits(s.Elapsed),s.OwnerState,s.OwnerKind,s.Cache,s.CachedKind},Json);
        foreach(var saved in historical)
        {
            if(!current.TryGetValue(saved.Index,out var source)||source.Kuid!=saved.Kuid||
                !source.RecordIds.SequenceEqual(saved.Records,StringComparer.Ordinal)||source.SourceKey!=saved.Records[0]||
                saved.HostKey!="signal:"+source.SourceKey||actualDefaults.IsExactDefinition88(source))
                throw new InvalidDataException("Historical signal index/KUID/ordered source aliases differ: "+saved.Index);
            string? scheduler=null;
            foreach(string record in saved.Records)
            {
                if(ordinal>=rows.Length||!record.StartsWith("signal:",StringComparison.Ordinal)||!records.Add(record)||
                    !identities.TryGetValue(record,out uint identity)||identity==0||identity>=2031||
                    rows[ordinal].Identity!=identity||rows[ordinal].RouteObjectId!=record)
                    throw new InvalidDataException("Original native schedule order/identity has no exact declared host alias.");
                var row=rows[ordinal++];
                if(!float.IsFinite(row.Elapsed)||row.Pending< -2||row.Ticks<0)
                    throw new InvalidDataException("Original signal scheduler state is invalid.");
                string actual=State(row);scheduler??=actual;
                if(actual!=scheduler)throw new InvalidDataException("Historical aliases have different scheduler words; a shared host index cannot overwrite one owner with another.");
            }
            selected.Add(source); // actual immutable source definition, never startup state
        }
        var excluded=actualDefinitions.Where(s=>!historical.Any(h=>h.Index==s.Index)).ToArray();
        if(ordinal!=181||rows.Select(s=>s.Identity).Distinct().Count()!=181||excluded.Length!=23||
            excluded.Any(s=>!actualDefaults.IsExactDefinition88(s))||excluded.Sum(s=>s.RecordIds.Count)!=46||
            excluded.SelectMany(s=>s.RecordIds).Distinct(StringComparer.Ordinal).Count()!=46||
            excluded.SelectMany(s=>s.RecordIds).Any(r=>!r.StartsWith("trackside:",StringComparison.Ordinal)||records.Contains(r)||!identities.ContainsKey(r)))
            throw new InvalidDataException("Only the23 independently typed default definitions/46 already-physical non-scheduler records may remain outside the historical host scope.");
        return selected.AsReadOnly();
    }
}
