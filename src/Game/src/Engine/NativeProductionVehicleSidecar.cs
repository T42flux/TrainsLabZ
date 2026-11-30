using System.Buffers.Binary;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class NativeProductionVehicleInputs
{
    private static (Vector3 A,Vector3 B,float Front,float Rear) SidecarContacts(JsonElement row)
    {
        var attachments=row.GetProperty("attachmentBits");
        Vector3 Point(JsonElement a)=>new(BitConverter.UInt32BitsToSingle(a[0].GetUInt32()),
            BitConverter.UInt32BitsToSingle(a[2].GetUInt32()),-BitConverter.UInt32BitsToSingle(a[1].GetUInt32()));
        float front=attachments.TryGetProperty("a.limfront",out var f)?-BitConverter.UInt32BitsToSingle(f[1].GetUInt32()):1;
        float rear=attachments.TryGetProperty("a.limback",out var r)?BitConverter.UInt32BitsToSingle(r[1].GetUInt32()):1;
        return (attachments.TryGetProperty("a.bog0",out var a)?Point(a):new(0,0,front),
            attachments.TryGetProperty("a.bog1",out var b)?Point(b):new(0,0,-rear),front,rear);
    }

    /// <summary>Optional pre-world binding for existing contact consumers. Uses
    /// the same portable sidecar as source geometry; validates before mutation.</summary>
    public static void BindSidecarContacts(SceneAssets assets,NativeVehicleInitialInputSidecar sidecar)
    {
        sidecar.ValidateScene(assets);
        var writes=new List<(ConsistPartData Part,Vector3 A,Vector3 B,float Front,float Rear)>();
        foreach(var part in assets.Consists.SelectMany(c=>c.Vehicles).SelectMany(v=>v.Parts))
        {
            if(part.IsBogey||!sidecar.Meshes.TryGetValue(assets.Meshes[part.MeshId].Name,out var row))continue;
            var c=SidecarContacts(row);
            if(part.OriginalContact0.HasValue&&part.OriginalContact0!=c.A||part.OriginalContact1.HasValue&&part.OriginalContact1!=c.B||
                part.OriginalCouplerFront.HasValue&&part.OriginalCouplerFront!=c.Front||part.OriginalCouplerRear.HasValue&&part.OriginalCouplerRear!=c.Rear)
                throw new InvalidDataException("Sidecar contradicts loaded source mesh contacts.");
            writes.Add((part,c.A,c.B,c.Front,c.Rear));
        }
        foreach(var w in writes){w.Part.OriginalContact0=w.A;w.Part.OriginalContact1=w.B;
            w.Part.OriginalCouplerFront=w.Front;w.Part.OriginalCouplerRear=w.Rear;}
    }

    /// <summary>Production initial binding without original profiles, research
    /// paths or archives. Authored seeds bind the sidecar to the loaded session.
    /// Physical graph and orientation are validated before motion publication.</summary>
    public static NativeProductionVehicleInputs CreateFromSidecar(TrainSim world,IReadOnlyList<MeshData> meshes,
        NativeVehicleInitialInputSidecar sidecar,AuthoredSeedCoordinateKind coordinateKind,
        Func<TrainVehicle,NativeMotionVehicle> motionFactory,bool authoredSubset=false)
    {
        if(coordinateKind is not (AuthoredSeedCoordinateKind.Raw or AuthoredSeedCoordinateKind.Resolved))
            throw new InvalidDataException("Unknown authored coordinate kind.");
        var actual=world.Trains.SelectMany(t=>t.Vehicles).ToArray();
        if(actual.Length==0&&!authoredSubset&&sidecar.Vehicles.GetArrayLength()==0&&sidecar.Trains.GetArrayLength()==0)return new NativeProductionVehicleInputs([],new()); // build97-fix1: a session with no trains yet
        if(authoredSubset)
        {
            if(actual.Where(v=>v.AuthoredSeed is null).Any(v=>!world.ValidateQuickDriveVehicleOrigin(v)))
                throw new InvalidDataException("Excluded restored vehicles lack validated original-template identities.");
            if(actual.Distinct().Count()!=actual.Length||actual.Select(v=>v.SourceKey).Distinct().Count()!=actual.Length||
                actual.Any(v=>v.SourceGeometry is not null))
                throw new InvalidDataException("Restored template/authored vehicle owners must be unique and unbound.");
            actual=actual.Where(v=>v.AuthoredSeed is not null).ToArray();
        }
        if(actual.Length==0||actual.Distinct().Count()!=actual.Length||actual.Select(v=>v.SourceKey).Distinct().Count()!=actual.Length||
            actual.Any(v=>v.SourceGeometry is not null||v.AuthoredSeed is null)||actual.Length!=sidecar.Vehicles.GetArrayLength())
            throw new InvalidDataException("Sidecar requires complete unique unbound authored production owners.");
        var source=actual.ToDictionary(v=>(v.SourceConsistIndex,v.SourceVehicleIndex));
        var groups=new List<TrainVehicle[]>();var orientation=new Dictionary<TrainVehicle,byte>();
        var hoses=new Dictionary<TrainVehicle,(bool Front,bool Rear)>();var spans=new Dictionary<TrainVehicle,NativeVehicleTrackOffsets>();
        int ci=0;
        foreach(var train in sidecar.Trains.EnumerateArray())
        {
            int count=train.GetProperty("count").GetInt32();byte[] evidence=Convert.FromHexString(train.GetProperty("headerHex").GetString()!);
            if(count<=0||evidence.Length!=28||BinaryPrimitives.ReadUInt32LittleEndian(evidence)!=0x74724374||
                BinaryPrimitives.ReadUInt32LittleEndian(evidence.AsSpan(24))!=count)
                throw new InvalidDataException("Invalid sidecar source train header evidence.");
            var group=new TrainVehicle[count];
            for(int vi=0;vi<count;vi++)
                group[vi]=source.TryGetValue((ci,vi),out var v)?v:throw new InvalidDataException("Missing sidecar production identity.");
            groups.Add(group);ci++;
        }
        foreach(var row in sidecar.Vehicles.EnumerateArray())
        {
            int consist=row.GetProperty("consist").GetInt32(),ordinal=row.GetProperty("vehicle").GetInt32();
            if(consist<0||consist>=groups.Count||ordinal<0||ordinal>=groups[consist].Length)
                throw new InvalidDataException("Invalid sidecar source ordinal.");
            var vehicle=groups[consist][ordinal];var seed=vehicle.AuthoredSeed!;seed.Validate();
            var fields=row.GetProperty("source");
            if(fields.GetArrayLength()!=13)throw new InvalidDataException("Unsupported sidecar source field layout.");
            uint U(int i)=>fields[i].GetUInt32();
            uint version=U(2),direction=U(3);
            if(seed.SessionSha256!=sidecar.SessionSha256||seed.ProfileSha256!=sidecar.ProfileSha256||
                seed.RecordOffset!=fields[0].GetInt32()||row.GetProperty("name").GetString()!=vehicle.Name||
                version is not (9 or 10 or 11)||direction>1||U(4)!=seed.Handle||U(5)!=seed.DistanceBits||U(6)!=(seed.Forward?1u:0u)||
                U(7)!=seed.ResolvedHandle||U(8)!=seed.ResolvedDistanceBits||U(9)!=(seed.ResolvedForward?1u:0u)||
                U(10)!=(seed.Legacy?1u:0u)||U(11)>255||U(12)>255)
                throw new InvalidDataException("Sidecar source identity/seed/version/direction mismatch.");
            var raw=row.GetProperty("profileEvidence");
            uint Evidence(string name)
            {
                byte[] bytes=Convert.FromHexString(raw.GetProperty(name).GetString()!);
                if(bytes.Length!=4)throw new InvalidDataException("Invalid raw source direction/version evidence.");
                return BinaryPrimitives.ReadUInt32LittleEndian(bytes);
            }
            byte[] coordinate=Convert.FromHexString(raw.GetProperty("coordinate").GetString()!);
            byte[] hose=Convert.FromHexString(raw.GetProperty("hoses").GetString()!);
            if(Evidence("version")!=version||Evidence("direction")!=direction||coordinate.Length!=16||hose.Length!=2||
                BinaryPrimitives.ReadUInt32LittleEndian(coordinate)!=0||BinaryPrimitives.ReadUInt32LittleEndian(coordinate.AsSpan(4))!=U(4)||
                BinaryPrimitives.ReadUInt32LittleEndian(coordinate.AsSpan(8))!=U(5)||BinaryPrimitives.ReadUInt32LittleEndian(coordinate.AsSpan(12))!=U(6)||
                hose[0]!=U(11)||hose[1]!=U(12))
                throw new InvalidDataException("Sidecar raw profile field evidence contradicts extracted fields.");
            var values=vehicle.SourceParts.Where(p=>!p.IsBogey).Select(p=>meshes[p.MeshId].Name).Distinct(StringComparer.Ordinal)
                .Where(sidecar.Meshes.ContainsKey).Select(name=>SidecarContacts(sidecar.Meshes[name]))
                .Select(c=>new NativeVehicleTrackOffsets(c.Front,c.Rear,c.A.Z,c.B.Z)).Distinct().ToArray();
            if(values.Length!=1)throw new InvalidDataException("Missing or conflicting exact loaded sidecar mesh spans.");
            orientation.Add(vehicle,(byte)direction);hoses.Add(vehicle,(U(11)!=0,U(12)!=0));spans.Add(vehicle,values[0]);
        }
        if(orientation.Count!=actual.Length||groups.Sum(g=>g.Length)!=actual.Length)
            throw new InvalidDataException("Incomplete sidecar source ownership coverage.");
        return Publish(actual,groups,orientation,hoses,spans,coordinateKind,motionFactory);
    }
}
