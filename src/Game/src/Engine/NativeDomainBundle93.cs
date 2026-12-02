using System.Collections.ObjectModel;
using System.Text.Json;
using TrainzLab.Engine.Surveyor.Backend20;

namespace TrainzLab.Engine;

/// <summary>Complete current native source, shared by population, rendering,
/// native factories and checkpoint reconstruction. No physical domain is reduced
/// to a base-world fallback. The original and current hashes are distinct.</summary>
public sealed class NativeDomainBundle93
{
    private readonly Dictionary<string,byte[]> files;
    private readonly byte[]? localSessionTrains98;
    private readonly string? localSessionTrainsSha256;
    internal string VehicleMemberSha256(string member) => member == NativeVehiclePopulation93.LocalSessionMember98
        ? localSessionTrainsSha256 ?? throw new InvalidDataException("Missing local TrainControls source.") : Hashes[member];
    public IReadOnlyDictionary<string,string> Hashes {get;}
    public IReadOnlyDictionary<string,string> OriginalHashes {get;}
    public string Fingerprint {get;}
    public NativeObsPopulation93 Obs {get;}
    public NativeVehiclePopulation93 Vehicles {get;}
    internal NativeVehiclePopulation93? OriginalMapVehicles98 {get;}
    public NativeLayerPopulation93 Layers {get;}
    public IReadOnlyDictionary<uint,byte> TrackLayers {get;}
    private byte[] combinedTrack; // build97-fix10: may take the live editor order of the identical records
    public byte[] CombinedTrack=>(byte[])combinedTrack.Clone();
    public NativeDomainBundle93(IReadOnlyDictionary<string,byte[]> original,IReadOnlyDictionary<string,byte[]> current,bool allowNewBookmark98=false)
        : this(original,current,allowNewBookmark98,false) { }
    internal NativeDomainBundle93(IReadOnlyDictionary<string,byte[]> original,IReadOnlyDictionary<string,byte[]> current,bool allowNewBookmark98,bool routeOnly98)
        : this(original,current,allowNewBookmark98,routeOnly98,null) { }
    internal NativeDomainBundle93(IReadOnlyDictionary<string,byte[]> original,IReadOnlyDictionary<string,byte[]> current,
        bool allowNewBookmark98,bool routeOnly98,byte[]? localSessionTrains98)
    {
        const string companion="port/surveyor-board-construction-v1.bin";
        files=current.ToDictionary(p=>p.Key,p=>(byte[])p.Value.Clone(),StringComparer.Ordinal);
        bool newBookmark=Surveyor.Native.SurveyorNativeBookmarks98.AdmitNew(original,files,allowNewBookmark98);
        if(original.Keys.Any(k=>!files.ContainsKey(k))||files.Keys.Any(k=>!original.ContainsKey(k)&&k!=companion&&
            !(newBookmark&&k==Surveyor.Native.SurveyorNativeBookmarks98.File)))throw new InvalidDataException("Native contribution dropped or introduced an unowned member.");
        Hashes=new ReadOnlyDictionary<string,string>(files.ToDictionary(p=>p.Key,p=>NativeDomainBytes93.Hash(p.Value),StringComparer.Ordinal));
        OriginalHashes=new ReadOnlyDictionary<string,string>(original.ToDictionary(p=>p.Key,p=>NativeDomainBytes93.Hash(p.Value),StringComparer.Ordinal));
        IEnumerable<KeyValuePair<string,string>> fingerprintMembers = Hashes;
        if (localSessionTrains98 is { Length: > 0 })
        {
            this.localSessionTrains98 = (byte[])localSessionTrains98.Clone();
            localSessionTrainsSha256 = NativeDomainBytes93.Hash(this.localSessionTrains98);
            fingerprintMembers = fingerprintMembers.Append(new(NativeVehiclePopulation93.LocalSessionMember98, localSessionTrainsSha256));
        }
        Fingerprint=NativeDomainBytes93.Hash(JsonSerializer.SerializeToUtf8Bytes(fingerprintMembers.OrderBy(p=>p.Key,StringComparer.Ordinal).ToArray()));
        Obs=new(original,files);Vehicles=new(files,routeOnly98,localSessionTrains98);
        if (routeOnly98)
            OriginalMapVehicles98 = localSessionTrainsSha256 is null && OriginalHashes["route/mapfile.trc"] == Hashes["route/mapfile.trc"]
                ? Vehicles : new NativeVehiclePopulation93(original, routeOnly98: true);
        // This is the ACTUAL current authoring composition owner, supporting
        // reciprocal cross-bank links and the native even/odd allocation law.
        var tracks=new SurveyorTrackBanks20(files["route/mapfile.trk"],files["session/profile.trk"]);combinedTrack=tracks.SnapshotCombined();
        foreach (var actor in Obs.Actors.Values)
            if (actor.Coordinate is { Edge: >= 0 } coordinate && tracks.Graph.IsDetachedLink98((uint)coordinate.Edge))
                Obs.RequireDormantCarriedFrame98(actor);
        Layers=new(original,files,Obs,Vehicles,tracks);
        TrackLayers=new ReadOnlyDictionary<uint,byte>(tracks.LayerReferences().ToDictionary(t=>t.Id,t=>t.Layer));
    }
    internal bool HasUnchangedRouteTrackBanks98 => !files.ContainsKey("session/profile.dat") &&
        OriginalHashes["route/mapfile.trk"] == Hashes["route/mapfile.trk"] &&
        OriginalHashes["session/profile.trk"] == Hashes["session/profile.trk"];

    internal void UseUnchangedRouteTrack98()
    {
        const string route = "route/mapfile.trk", profile = "session/profile.trk";
        var session = new Surveyor.Native.SurveyorNativeTrack(files[profile]);
        if (!HasUnchangedRouteTrackBanks98 || session.RawLinks.Count != 0 || session.RawKnots.Count != 0)
            throw new InvalidDataException("The original route track cannot represent a changed or nonempty session network.");
        combinedTrack = (byte[])files[route].Clone();
    }

    /// <summary>build97-fix10: the live editor graph lists the same records in creation order; take that order (only) when
    /// every record and both bank headers are byte-identical, so a projection over the live editor binding is accepted.</summary>
    internal NativeDomainBundle93 WithLiveTrack97f10(byte[] live)
    {
        if(!live.AsSpan().SequenceEqual(combinedTrack)&&SameTrackRecords97f10(live,combinedTrack))combinedTrack=(byte[])live.Clone();
        return this;
    }
    private static bool SameTrackRecords97f10(byte[] a,byte[] b)
    {
        try
        {
            if(a.Length!=b.Length||!a.AsSpan(0,12).SequenceEqual(b.AsSpan(0,12)))return false;
            var la=new TrainzLab.Engine.Surveyor.Native.SurveyorNativeRecords(a,0,2);var lb=new TrainzLab.Engine.Surveyor.Native.SurveyorNativeRecords(b,0,2);
            var ka=new TrainzLab.Engine.Surveyor.Native.SurveyorNativeRecords(a,la.EndOffset);var kb=new TrainzLab.Engine.Surveyor.Native.SurveyorNativeRecords(b,lb.EndOffset);
            if(la.EndOffset!=lb.EndOffset||la.Records.Count!=lb.Records.Count||ka.Records.Count!=kb.Records.Count)return false;
            static Dictionary<uint,(int Offset,int Length)> Rows(TrainzLab.Engine.Surveyor.Native.SurveyorNativeRecords r)=>r.Records.ToDictionary(x=>x.Id,x=>(x.Offset,20+x.PayloadLength));
            bool Same(TrainzLab.Engine.Surveyor.Native.SurveyorNativeRecords x,TrainzLab.Engine.Surveyor.Native.SurveyorNativeRecords y)
            {
                var rx=Rows(x);var ry=Rows(y);if(rx.Count!=ry.Count)return false;
                foreach(var p in rx){if(!ry.TryGetValue(p.Key,out var q)||q.Length!=p.Value.Length||!a.AsSpan(p.Value.Offset,p.Value.Length).SequenceEqual(b.AsSpan(q.Offset,q.Length)))return false;}
                return true;
            }
            return Same(la,lb)&&Same(ka,kb);
        }
        catch(Exception e)when(e is InvalidDataException or ArgumentException or KeyNotFoundException){return false;}
    }
    public byte[] Member(string name)=>(byte[])files[name].Clone();
    public IReadOnlyDictionary<string,byte[]> Capture()=>files.ToDictionary(p=>p.Key,p=>(byte[])p.Value.Clone(),StringComparer.Ordinal);
    internal void RequireHydration97f11(NativeEditorHydrationContract93 hydration)
    {
        hydration.RequireCurrent(files);
        hydration.RequireLocalSessionTrains98(localSessionTrains98);
    }

    public void RequireSame(IReadOnlyDictionary<string,byte[]> actual)
    {
        if(actual.Count!=Hashes.Count||actual.Any(p=>!Hashes.TryGetValue(p.Key,out var hash)||NativeDomainBytes93.Hash(p.Value)!=hash))throw new InvalidDataException("Native domain source changed after complete source admission.");
    }
}
