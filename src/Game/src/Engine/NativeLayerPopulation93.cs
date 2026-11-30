using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.CoreOperations18;

namespace TrainzLab.Engine;

public sealed record NativeLayerMember93(string Domain,string Key,byte Slot);

/// <summary>Full current native layer membership, ordering, flags and session
/// visibility overrides. A table deletion is legal only after ALL actual native
/// domains have removed/reassigned their references. Lock/name remain metadata.</summary>
public sealed class NativeLayerPopulation93
{
    private readonly SurveyorLayerMembership18 layers;
    public IReadOnlyList<NativeLayerMember93> Members {get;}
    public IReadOnlyList<byte> CreatedSlots {get;}
    public IReadOnlyList<byte> RetiredSlots {get;}
    public string Fingerprint {get;}
    public NativeLayerPopulation93(IReadOnlyDictionary<string,byte[]> original,IReadOnlyDictionary<string,byte[]> current,NativeObsPopulation93 obs,NativeVehiclePopulation93 vehicles,SurveyorTrackBanks20 tracks)
    {
        layers=new(current["route/mapfile.lyr"],current["session/profile.lyr"]);
        var before=new SurveyorLayerMembership18(original["route/mapfile.lyr"],original["session/profile.lyr"]);
        var old=before.Rows(1).Concat(before.Rows(2)).Select(r=>r.Slot).ToHashSet();var now=layers.Rows(1).Concat(layers.Rows(2)).Select(r=>r.Slot).ToHashSet();
        CreatedSlots=now.Except(old).ToArray();RetiredSlots=old.Except(now).ToArray();
        layers.ValidateSave(original["route/mapfile.lyr"],original["session/profile.lyr"],CreatedSlots,RetiredSlots,
            serializedLayerBanks:true);
        var members=new List<NativeLayerMember93>();
        members.AddRange(obs.Actors.Values.Select(a=>new NativeLayerMember93("OBS",a.Key.ToString(),a.Layer)));
        members.AddRange(vehicles.Vehicles.Select(v=>new NativeLayerMember93("vehicle",v.Member+":"+v.TrainId+":"+v.Ordinal,v.Layer)));
        members.AddRange(tracks.LayerReferences().Select(t=>new NativeLayerMember93("TRK",t.RelativeFile+":"+t.Id,t.Layer)));
        foreach(var member in members)if(!now.Contains(member.Slot))throw new InvalidDataException("Native layer retirement left a live "+member.Domain+" member in missing slot "+member.Slot+": "+member.Key);
        Members=members.AsReadOnly();Fingerprint=layers.Fingerprint;
    }
    public byte Flags(byte slot)=>layers.EffectiveFlags(slot);
    public bool Hidden(byte slot)=>(Flags(slot)&4)!=0;
    public byte[] Encode(int bank)=>layers.Encode(bank);
}
