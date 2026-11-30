using System.Buffers.Binary;
using System.Collections.Frozen;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Initial source-asset spans and source-session physical endpoints.
/// This producer is independent of fitted poses, yaw, fitted Reversed and current
/// train membership. It does not restore native cached gaps or mutable physics.</summary>
public sealed partial class NativeProductionVehicleInputs
{
    public IReadOnlyList<NativeAuthoredVehicleBinding> Bindings { get; }
    public IReadOnlyDictionary<TrainVehicle,byte> ControlOrientation { get; }

    private NativeProductionVehicleInputs(NativeAuthoredVehicleBinding[] bindings,
        Dictionary<TrainVehicle,byte> orientation)
    { Bindings=Array.AsReadOnly(bindings);ControlOrientation=orientation.ToFrozenDictionary(); }

    /// <summary>Bind additional source mesh contacts by exact loaded mesh identity,
    /// before constructing the world. Catalogs are generated from original JA
    /// config/mesh bytes; a native snapshot is never a geometry catalog.</summary>
    public static void BindSourceContacts(SceneAssets assets,string metadataPath)
    {
        using var doc=JsonDocument.Parse(File.ReadAllBytes(metadataPath));var root=doc.RootElement;
        if(root.GetProperty("schema").GetString()!="trainzlab-original-contact-metadata/1")
            throw new InvalidDataException("Unknown source contact catalog schema.");
        var rows=root.GetProperty("meshes");
        var pending=new List<Action>();
        foreach(var part in assets.Consists.SelectMany(c=>c.Vehicles).SelectMany(v=>v.Parts))
        {
            if(part.IsBogey||!rows.TryGetProperty(assets.Meshes[part.MeshId].Name,out var row))continue;
            string? hash=row.GetProperty("sha256").GetString();
            if(hash is null||hash.Length!=64||hash.Any(c=>!Uri.IsHexDigit(c)))
                throw new InvalidDataException("Missing source mesh provenance.");
            var contacts=OriginalVehicleContacts.Resolve(row.GetProperty("attachments"));
            var limits=OriginalVehicleContacts.ResolveLimits(row.GetProperty("attachments"));
            if(part.OriginalContact0.HasValue&&part.OriginalContact0!=contacts.Contact0||
                part.OriginalContact1.HasValue&&part.OriginalContact1!=contacts.Contact1||
                part.OriginalCouplerFront.HasValue&&part.OriginalCouplerFront!=limits.Front||
                part.OriginalCouplerRear.HasValue&&part.OriginalCouplerRear!=limits.Rear)
                throw new InvalidDataException("Source contacts contradict already loaded mesh metadata.");
            pending.Add(()=>{part.OriginalContact0=contacts.Contact0;part.OriginalContact1=contacts.Contact1;
                part.OriginalCouplerFront=limits.Front;part.OriginalCouplerRear=limits.Rear;});
        }
        foreach(var bind in pending)bind();
    }

    /// <summary>0x5cb970 mesh precache fields, retaining bogie ordinals and signs.
    /// OriginalContact0/1 are (x,z,-y), so their Z is already the native offset.
    /// ContactFrontZ/RearZ sort endpoints and therefore cannot supply ordinals.</summary>
    public static NativeVehicleTrackOffsets Spans(TrainVehicle vehicle)
    {
        var values=vehicle.SourceParts.Where(p=>!p.IsBogey&&
            p.OriginalCouplerFront.HasValue&&p.OriginalCouplerRear.HasValue&&
            p.OriginalContact0.HasValue&&p.OriginalContact1.HasValue)
            .Select(p=>new NativeVehicleTrackOffsets(p.OriginalCouplerFront!.Value,
                p.OriginalCouplerRear!.Value,p.OriginalContact0!.Value.Z,p.OriginalContact1!.Value.Z))
            .Distinct().ToArray();
        if(values.Length!=1||new[]{values[0].FrontCoupler,values[0].RearCoupler,
            values[0].Bogie0,values[0].Bogie1}.Any(v=>!float.IsFinite(v)))
            throw new InvalidDataException($"{vehicle.SourceKey}: missing or ambiguous source mesh spans.");
        return values[0];
    }

    /// <summary>Read the loaded export and its original profile together. Supports
    /// source train records containing TrainCar v9/v10. A supplied motion factory must
    /// return unique, durable, initially unlinked owners; their non-topology state
    /// remains its responsibility. All validation precedes physical-link writes.</summary>
    public static NativeProductionVehicleInputs Create(TrainSim world,string sessionPath,
        string profilePath,AuthoredSeedCoordinateKind coordinateKind,
        Func<TrainVehicle,NativeMotionVehicle> motionFactory)
    {
        if(coordinateKind is not (AuthoredSeedCoordinateKind.Raw or AuthoredSeedCoordinateKind.Resolved))
            throw new InvalidDataException("Unknown authored coordinate kind.");
        byte[] sessionBytes=File.ReadAllBytes(sessionPath),profile=File.ReadAllBytes(profilePath);
        string sessionHash=Convert.ToHexString(SHA256.HashData(sessionBytes)).ToLowerInvariant();
        string profileHash=Convert.ToHexString(SHA256.HashData(profile)).ToLowerInvariant();
        using var doc=JsonDocument.Parse(sessionBytes);var root=doc.RootElement;
        uint Word(int p)
        {
            if(p<0||p>profile.Length-4)throw new InvalidDataException("Truncated source vehicle record.");
            return BinaryPrimitives.ReadUInt32LittleEndian(profile.AsSpan(p,4));
        }
        if(root.GetProperty("schema").GetString()!="native-session/1"||
            root.GetProperty("sourceSha256").GetString()!=profileHash||
            Word(0)!=3||Word(8)!=5||Word(12)!=0||Word(16)!=0)
            throw new InvalidDataException("Unsupported or mismatched original session profile.");
        var actual=world.Trains.SelectMany(t=>t.Vehicles).ToArray();
        if(actual.Length==0||actual.Distinct().Count()!=actual.Length||
            actual.Select(v=>v.SourceKey).Distinct(StringComparer.Ordinal).Count()!=actual.Length||
            actual.Any(v=>v.SourceGeometry is not null||v.AuthoredSeed is null))
            throw new InvalidDataException("Source inputs require unique unbound authored vehicles.");
        var bySource=actual.ToDictionary(v=>(v.SourceConsistIndex,v.SourceVehicleIndex));
        var orientation=new Dictionary<TrainVehicle,byte>();
        var hoses=new Dictionary<TrainVehicle,(bool Front,bool Rear)>();
        var groups=new List<TrainVehicle[]>();var offsets=new Dictionary<TrainVehicle,NativeVehicleTrackOffsets>();
        int ci=0;
        foreach(var train in root.GetProperty("trains").EnumerateArray())
        {
            int tp=train.GetProperty("sourceTrainOffset").GetInt32();
            if(Word(tp)!=0x74724374||Word(tp+24)!=train.GetProperty("declaredVehicles").GetUInt32())
                throw new InvalidDataException("Invalid source train header/count.");
            var group=new List<TrainVehicle>();int vi=0;
            foreach(var row in train.GetProperty("vehicles").EnumerateArray())
            {
                if(!bySource.TryGetValue((ci,vi++),out var vehicle))
                    throw new InvalidDataException("Loaded vehicle identities do not cover the source session.");
                var seed=vehicle.AuthoredSeed!;seed.Validate();
                int p=row.GetProperty("sourceOffset").GetInt32(),name=row.GetProperty("nameOffset").GetInt32();
                uint reverse=Word(name-72);
                if(seed.SessionSha256!=sessionHash||seed.ProfileSha256!=profileHash||seed.RecordOffset!=p||
                    row.GetProperty("name").GetString()!=vehicle.Name||Word(name-63) is not (9 or 10 or 11)||reverse>1||
                    Word(p)!=0||Word(p+4)!=seed.Handle||Word(p+8)!=seed.DistanceBits||Word(p+12)!=(seed.Forward?1u:0u)||
                    p>profile.Length-36)
                    throw new InvalidDataException("Source identity/TrainCar version/orientation/coordinate mismatch.");
                // Source per-car direction precedes the v9 TrainCar stream. It
                // is not the third word of a KUID revision used by this producer.
                orientation.Add(vehicle,(byte)reverse);
                hoses.Add(vehicle,(profile[p+34]!=0,profile[p+35]!=0));
                offsets.Add(vehicle,Spans(vehicle));group.Add(vehicle);
            }
            if(group.Count!=train.GetProperty("declaredVehicles").GetInt32())
                throw new InvalidDataException("Source train coverage differs from declaration.");
            groups.Add(group.ToArray());ci++;
        }
        if(orientation.Count!=actual.Length||orientation.Count!=root.GetProperty("vehicles").GetInt32())
            throw new InvalidDataException("Incomplete source session coverage.");
        return Publish(actual,groups,orientation,hoses,offsets,coordinateKind,motionFactory);
    }

    private static NativeProductionVehicleInputs Publish(TrainVehicle[] actual,
        IReadOnlyList<TrainVehicle[]> groups,Dictionary<TrainVehicle,byte> orientation,
        IReadOnlyDictionary<TrainVehicle,(bool Front,bool Rear)> hoses,
        IReadOnlyDictionary<TrainVehicle,NativeVehicleTrackOffsets> offsets,
        AuthoredSeedCoordinateKind coordinateKind,Func<TrainVehicle,NativeMotionVehicle> motionFactory)
    {
        // Build and validate the complete proposed graph using production vehicle
        // identities. Caller-supplied motion objects are not even requested until
        // topology, reciprocity and computed orientation have been checked.
        var proposed=new Dictionary<TrainVehicle,(TrainVehicle? Front,TrainVehicle? Rear)>();
        foreach(var group in groups)
            for(int i=0;i<group.Length;i++)
            {
                var vehicle=group[i];var previous=i>0?group[i-1]:null;
                var next=i+1<group.Length?group[i+1]:null;
                proposed.Add(vehicle,orientation[vehicle]!=0?(next,previous):(previous,next));
            }
        foreach(var pair in proposed)
            foreach(var peer in new[]{pair.Value.Front,pair.Value.Rear})
                if(peer is not null&&(ReferenceEquals(peer,pair.Key)||!proposed.TryGetValue(peer,out var ends)||
                    (ends.Front!=pair.Key&&ends.Rear!=pair.Key)))
                    throw new InvalidDataException("Nonreciprocal proposed source physical graph.");
        foreach(var group in groups)
            for(int i=1;i<group.Length;i++)
            {
                var owner=group[i];var peer=group[i-1];var a=proposed[owner];var b=proposed[peer];
                bool same=peer==a.Front?owner!=b.Front:
                    peer==a.Rear&&owner!=b.Front?owner!=b.Rear:true;
                byte computed=(byte)((orientation[peer]!=0)==same?1:0);
                if(computed!=orientation[owner])
                    throw new InvalidDataException("Source physical graph contradicts serialized member direction.");
                orientation[owner]=computed;
            }
        var motions=actual.ToDictionary(v=>v,motionFactory);
        if(motions.Values.Any(m=>m is null||m.Front is not null||m.Rear is not null)||
            motions.Values.Distinct().Count()!=actual.Length||motions.Any(p=>p.Value.Id!=p.Key.SourceKey))
            throw new InvalidDataException("Motion factory must provide unique unlinked source-key owners.");
        var bindings=actual.Select(vehicle=>
        {
            var seed=vehicle.AuthoredSeed!;
            var coordinate=coordinateKind==AuthoredSeedCoordinateKind.Raw
                ?new NativeTrackCoordinate((int)seed.Handle,BitConverter.UInt32BitsToSingle(seed.DistanceBits),seed.Forward)
                :new NativeTrackCoordinate((int)seed.ResolvedHandle,BitConverter.UInt32BitsToSingle(seed.ResolvedDistanceBits),seed.ResolvedForward);
            return new NativeAuthoredVehicleBinding(vehicle,new(){Motion=motions[vehicle],
                Coordinate=coordinate,Offsets=offsets[vehicle]},coordinateKind);
        }).ToArray();
        // Allocate/freeze everything which can fail before the publication seam.
        var result=new NativeProductionVehicleInputs(bindings,orientation);
        var writes=actual.Select(vehicle=>
        {
            var ends=proposed[vehicle];var hose=hoses[vehicle];
            return (Motion:motions[vehicle],Front:ends.Front is {} front?motions[front]:null,
                Rear:ends.Rear is {} rear?motions[rear]:null,Hose:hose);
        }).ToArray();
        foreach(var write in writes)
        {
            write.Motion.Front=write.Front;write.Motion.Rear=write.Rear;
            (write.Motion.FrontConnected,write.Motion.RearConnected)=write.Hose;
        }
        return result;
    }

    /// <summary>Exact 0x51d834 relative-direction helper. Like the original,
    /// unrelated/nonreciprocal objects return true; valid source construction
    /// uses reciprocal peers. No coordinate-facing or yaw comparison occurs.</summary>
    public static bool SameDirection(NativeMotionVehicle owner,NativeMotionVehicle peer)
    {
        if(ReferenceEquals(peer,owner.Front))return !ReferenceEquals(owner,peer.Front);
        if(ReferenceEquals(peer,owner.Rear)&&!ReferenceEquals(owner,peer.Front))
            return !ReferenceEquals(owner,peer.Rear);
        return true;
    }
}
