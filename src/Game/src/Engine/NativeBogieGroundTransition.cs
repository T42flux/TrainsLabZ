using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Original Bogey 0x54d088: one shared RNG draw, retained ground
/// position, then the contiguous a.ground%d attachment emissions. Original
/// FXSpark CPU ownership feeds a separate immutable raster bridge.</summary>
public sealed class NativeBogieGroundTransition
{
    public const string MetadataSha256="fae6d451a8f0d909b38d34d0874cca6fbf1d40331c01c59668c65d61aff8062b";
    public sealed class State
    {
        // 0x54fdb8 allocates the FXSpark unconditionally; retirement clears it.
        public bool EffectPresent {get;set;}=true;
        public bool VehiclePresent {get;set;}=true;
        public uint OwnerSector {get;set;}
        public Vector3 RetainedPosition {get;set;}
        public long RandomDraws {get;internal set;}
        public long Updates {get;internal set;}
    }
    public sealed record Attachment(Vector3 Translation,float[] WorldMatrix);
    public sealed record Emission(string VehicleId,int PartIndex,int AttachmentIndex,NativeVehicleTrackPoint Point);
    private readonly IReadOnlyList<MeshData> _meshes;
    private readonly Dictionary<string,Vector3[]> _profiles=new(StringComparer.Ordinal);
    private readonly Dictionary<(TrainVehicle,ConsistPartData),State> _states=[];
    private readonly List<Emission> _emissions=[];
    private readonly Dictionary<(TrainVehicle,ConsistPartData),Vector3> _sparkPrevious=[];
    private sealed record LogicalBogieDescriptor(IReadOnlyList<ConsistPartData> Parts,
        ConsistPartData[] Owners,int[] Indices,System.Globalization.NumberFormatInfo Format,
        (float Offset,bool Reversed)[] Definitions);
    private readonly Dictionary<TrainVehicle,LogicalBogieDescriptor> _logicalBogies=[];
    private readonly Func<float,float,float> _random;
    public NativeSparkSystem Sparks {get;}
    public string SparkTexturePath {get;}
    public long DrainedEmissions {get;private set;}
    public IReadOnlyList<Emission> DrainEmissions()
    {
        var rows=_emissions.Count==0?Array.Empty<Emission>():_emissions.ToArray();
        DrainedEmissions+=rows.Length;_emissions.Clear();return rows;
    }
    public IReadOnlyList<Emission> Emissions=>_emissions.AsReadOnly();
    public int StateCount=>_states.Count;
    public long RandomDraws=>_states.Values.Sum(s=>s.RandomDraws);
    public long Updates=>_states.Values.Sum(s=>s.Updates);

    public NativeBogieGroundTransition(SceneAssets assets,Func<float,float,float> random)
    {
        ArgumentNullException.ThrowIfNull(assets);ArgumentNullException.ThrowIfNull(random);
        _meshes=assets.Meshes;_random=random;Sparks=new(random);
        SparkTexturePath=Path.Combine(assets.AssetsDir,"physics","derail-spark.png");
        if(!Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(SparkTexturePath)))
            .Equals("f6d3e96b03970d010be56c51f333840d36a441fa17cb95322288c622d49fb77f",StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Original Data.ja spark texture fingerprint differs.");
        byte[] bytes=File.ReadAllBytes(Path.Combine(assets.AssetsDir,"physics","bogie-ground-v1.json"));
        if(!Convert.ToHexString(SHA256.HashData(bytes)).Equals(MetadataSha256,StringComparison.OrdinalIgnoreCase)&&
            !IsReviewedBuiltinGroundMetadata(assets,bytes))
            throw new InvalidDataException("Original bogie ground metadata fingerprint differs.");
        using var json=JsonDocument.Parse(bytes);var root=json.RootElement;
        if(root.GetProperty("schema").GetString()!="trainzlab-bogie-ground/1")
            throw new InvalidDataException("Unsupported original bogie ground metadata schema.");
        foreach(var row in root.GetProperty("profiles").EnumerateObject())
        {
            var points=row.Value.GetProperty("points").EnumerateArray().Select(p=>new Vector3(p[0].GetSingle(),p[1].GetSingle(),p[2].GetSingle())).ToArray();
            if(points.Any(p=>!float.IsFinite(p.X)||!float.IsFinite(p.Y)||!float.IsFinite(p.Z)))
                throw new InvalidDataException("Nonfinite source bogie attachment.");
            _profiles.Add(row.Name,points);
        }
        foreach (var vehicle in assets.PreparedVehicles98)
            foreach (var (mesh, points) in vehicle.GroundAttachments)
                _profiles.Add(mesh, points);
    }

    private static bool IsReviewedBuiltinGroundMetadata(SceneAssets assets,byte[] bytes)
    {
        if(!Convert.ToHexString(SHA256.HashData(bytes)).Equals(
            "15813aecfc9a4e7b43058980cac5776ed5ee691c6c812b64c93a4a432880b02f",StringComparison.OrdinalIgnoreCase))return false;
        if(assets.MapId!="british-midlands"||NativeRouteContent111.SignalSource(assets.MapId,
            Path.Combine(assets.AssetsDir,"maps",assets.MapId)).File!="default-signal-admission83-british-builtin.json")return false;
        // This known historical profile corpus belongs to this exact old stock
        // geometry/template domain; accepting it is never a generic hash fallback.
        (string File,string Sha)[] corpus=[
            ("catalog/meshes.bin","6c0144e62154a48bae4d0b40f18da34f1eed98d5e0f2bbb8812c8e95040cdcc7"),
            ("catalog/manifest.json","0d1ee6888fea097c7d1bbd08ce8a045e7b4e53ce64c4521462cdcee059a1e8d5"),
            ("catalog/quickdrive_vehicle_templates.json","ba1f3f7d0315e4be9bdc36927d5564e78a5ea4f69f1938007e7bd7dd5dae83d7")];
        foreach(var pin in corpus)
        {
            using var stream=File.OpenRead(Path.Combine(assets.AssetsDir,pin.File));
            if(!Convert.ToHexString(SHA256.HashData(stream)).Equals(pin.Sha,StringComparison.OrdinalIgnoreCase))return false;
        }
        return true;
    }

    /// <summary>Install the actual admission callbacks. Headless sessions still
    /// reset their real logical engine channel; audible playback is the host's
    /// engine-only reset adapter (currently one desktop voice per train).</summary>
    public void Bind(TrainSim world,Action<TrainVehicle>? resetEngineSound,IReadOnlySet<string>? preservedUnpublished=null)
    {
        foreach(var car in NativeSparkSystem.CurrentLiveVehicles((world.NativeWorld??throw new InvalidDataException("Spark owner requires the actual manager roster.")).Managers))
        {
            LogicalBogiesFor(car);
            foreach(var part in car.SourceParts.Where(p=>p.IsBogey))Profile(part);
            // Explicit saved absence stays lazy; metadata above is still
            // validated and the genuine future admission path bootstraps it.
            if(preservedUnpublished?.Contains(car.SourceKey)!=true)
                world.BootstrapNativeBogieHistory(car);
            EnsureEffects(world,car);
        }
        world.BindNativeBogieRetirement(Retire);
        world.BindNativeDerailAdmission((car,part)=>Apply(world,car,part),car=>
        {
            world.SoundChannels(car).SetBits(0,0);
            resetEngineSound?.Invoke(car);
        });
        world.BindNativeBogieDefinitions(SourceBogieDefinitions);
    }

    public bool TryState(TrainVehicle car,ConsistPartData part,out State state)
        =>_states.TryGetValue((car,part),out state!);

    /// <summary>The unchanged content exporter emits one part per material as
    /// bogey{source attachment ordinal}_{material chunk}. These chunks share a
    /// single native Bogey/FXSpark owner; they must not each draw random words.</summary>
    // build94-fix1: QuickDrive-placed cars hold parts as ReadOnlyCollection<ConsistPartData> (template parts.AsReadOnly()),
    // which missed every memo below, so each spawned car re-parsed its bogies with new lists/dictionaries/LINQ per frame
    // (the top many-train allocators). A ReadOnlyCollection's indexer is a plain read of its wrapped list.
    internal static bool PlainParts94f1(IReadOnlyList<ConsistPartData>? parts)
        => parts is ConsistPartData[] || parts?.GetType() == typeof(List<ConsistPartData>) ||
           parts?.GetType() == typeof(System.Collections.ObjectModel.ReadOnlyCollection<ConsistPartData>);
    private sealed class LogicalMemo93{public required ConsistPartData[] Owners;public required int[] Indices;public required object Format;}
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object,LogicalMemo93> logicalMemo93=new();
    /// <summary>build93-fix1: memoised per concrete parts list (per car per frame
    /// callers). Same result; element references and number format re-checked,
    /// custom collections/cultures keep the uncached parser.</summary>
    public static IReadOnlyList<int> LogicalBogies(IReadOnlyList<ConsistPartData> parts)
    {
        if(PlainParts94f1(parts)&&
            System.Globalization.CultureInfo.CurrentCulture.GetType()==typeof(System.Globalization.CultureInfo)&&
            System.Globalization.NumberFormatInfo.CurrentInfo is{} format)
        {
            if(logicalMemo93.TryGetValue(parts,out var memo)&&ReferenceEquals(memo.Format,format)&&memo.Owners.Length==parts.Count)
            {
                bool same=true;
                for(int i=0;i<memo.Owners.Length;i++)if(!ReferenceEquals(memo.Owners[i],parts[i])){same=false;break;}
                if(same)return memo.Indices;
            }
            var indices=((List<int>)LogicalBogiesUncached93(parts)).ToArray();
            var owners=new ConsistPartData[parts.Count];for(int i=0;i<owners.Length;i++)owners[i]=parts[i];
            logicalMemo93.AddOrUpdate(parts,new LogicalMemo93{Owners=owners,Indices=indices,Format=format});
            return indices;
        }
        return LogicalBogiesUncached93(parts);
    }
    private static IReadOnlyList<int> LogicalBogiesUncached93(IReadOnlyList<ConsistPartData> parts)
    {
        var first=new Dictionary<int,int>();var result=new List<int>();
        for(int i=0;i<parts.Count;i++)
        {
            var part=parts[i];if(!part.IsBogey)continue;
            int split=part.Name.IndexOf('_');
            if(!part.Name.StartsWith("bogey",StringComparison.Ordinal)||split<=5||
                !int.TryParse(part.Name.AsSpan(5,split-5),out int ordinal)||ordinal<0||
                !int.TryParse(part.Name.AsSpan(split+1),out int chunk)||chunk<0)
                throw new InvalidDataException("Bogie part has no source-exporter instance identity: "+part.Name);
            if(first.TryGetValue(ordinal,out int previous))
            {
                var owner=parts[previous];
                if(owner.Offset!=part.Offset||BitConverter.SingleToUInt32Bits(owner.YawDeg)!=BitConverter.SingleToUInt32Bits(part.YawDeg))
                    throw new InvalidDataException("Material chunks disagree on their source bogie owner.");
            }
            else{first.Add(ordinal,i);result.Add(i);}
        }
        return result;
    }
    private IReadOnlyList<int> LogicalBogiesFor(TrainVehicle car)
    {
        var parts=car.SourceParts;
        // Do not introduce GetFormat calls on an overridden culture or unknown list.
        if(!PlainParts94f1(parts) ||
            System.Globalization.CultureInfo.CurrentCulture.GetType()!=typeof(System.Globalization.CultureInfo))
        {_logicalBogies.Remove(car);return LogicalBogies(parts);}
        var format=System.Globalization.NumberFormatInfo.CurrentInfo;
        if(_logicalBogies.TryGetValue(car,out var cached)&&ReferenceEquals(cached.Parts,parts)&&
            ReferenceEquals(cached.Format,format)&&cached.Owners.Length==parts.Count)
        {
            bool same=true;
            // ConsistPartData is sealed; Name/IsBogey/Offset/YawDeg are init-only.
            // Replacing/reordering a mutable list element must invalidate this descriptor.
            for(int i=0;i<cached.Owners.Length;i++)
                if(!ReferenceEquals(cached.Owners[i],parts[i])){same=false;break;}
            if(same)return cached.Indices;
        }
        var indices=LogicalBogies(parts).ToArray();
        var owners=new ConsistPartData[parts.Count];
        for(int i=0;i<owners.Length;i++)owners[i]=parts[i];
        var definitions=new (float Offset,bool Reversed)[indices.Length];
        for(int i=0;i<definitions.Length;i++)
        {var part=parts[indices[i]];definitions[i]=(part.Offset.Z,part.YawDeg!=0);}
        _logicalBogies[car]=new(parts,owners,indices,format,definitions);
        return indices;
    }
    internal IReadOnlyList<(float Offset,bool Reversed)>? SourceBogieDefinitions(TrainVehicle car)
    {
        var parts=car.SourceParts;
        // Return null WITHOUT parsing/getter work so the caller retains its original
        // complete parser/LINQ path for observable custom collections/cultures.
        if(!PlainParts94f1(parts) ||
            System.Globalization.CultureInfo.CurrentCulture.GetType()!=typeof(System.Globalization.CultureInfo))
        {_logicalBogies.Remove(car);return null;}

        var indices=LogicalBogiesFor(car);
        return _logicalBogies.TryGetValue(car,out var cached)&&ReferenceEquals(cached.Indices,indices)
            ?cached.Definitions:null;
    }
    private static int SinglePartIndex(IReadOnlyList<ConsistPartData> parts,ConsistPartData part)
    {
        // Preserve the original observable getter path for custom collections.
        if(!PlainParts94f1(parts))
            return SinglePartIndexUncached(parts,part);
        int count=parts.Count,found=-1;
        for(int i=0;i<count;i++)
            if(ReferenceEquals(parts[i],part))
            {
                // Ask LINQ for its original localized predicate-Single exception.
                if(found>=0)return Enumerable.Repeat(0,2).Single(static _=>true);
                found=i;
            }
        return found>=0?found:Enumerable.Empty<int>().Single(static _=>true);
    }
    private static int SinglePartIndexUncached(IReadOnlyList<ConsistPartData> parts,ConsistPartData part)
        =>Enumerable.Range(0,parts.Count).Single(i=>ReferenceEquals(parts[i],part));
    public void Retire(TrainVehicle car)
    {
        _logicalBogies.Remove(car);
        foreach(var key in _states.Keys.Where(k=>ReferenceEquals(k.Item1,car)).ToArray())
        {var state=_states[key];state.EffectPresent=false;state.VehiclePresent=false;_states.Remove(key);}
        foreach(var key in _sparkPrevious.Keys.Where(k=>ReferenceEquals(k.Item1,car)).ToArray())_sparkPrevious.Remove(key);
        _emissions.RemoveAll(e=>e.VehicleId==car.SourceKey);Sparks.RetireVehicle(car.SourceKey);
    }
    private Vector3[] Profile(ConsistPartData part)
    {
        if(part.MeshId<0||part.MeshId>=_meshes.Count||!_profiles.TryGetValue(_meshes[part.MeshId].Name,out var points))
            throw new InvalidDataException("No source ground-attachment profile for bogie mesh "+part.MeshId+" / "+part.Name);
        return points;
    }

    private void Apply(TrainSim world,TrainVehicle car,ConsistPartData part)
    {
        var points=Profile(part);
        var binding=world.AuthoredGeometry??throw new InvalidOperationException("Bogie ground transition requires the authored route.");
        var source=car.SourceGeometry??throw new InvalidDataException("Bogie transition has no source car.");
        var history=world.EnsureNativeRigidHistory(car);
        EnsureEffects(world,car);
        if(!_states.TryGetValue((car,part),out var state))
            _states.Add((car,part),state=new(){OwnerSector=world.NativeBogieEffectSector(car)});
        NativeTrackCoordinate coordinate=default;bool advanced=false;
        NativeVehicleTrackPoint Sample()
        {
            if(!advanced)
            {
                coordinate=NativeTrackTraversal.Advance(binding.Route.Route,source.Coordinate,part.Offset.Z).Coordinate;
                advanced=true;
            }
            return binding.Route.Route.SamplePoint(coordinate);
        }
        float[]? matrix=null;
        Attachment? Ground(int index)
        {
            if(index>=points.Length)return null;
            if(matrix is null)
            {
                // The attachment owner retains its actual last post's local
                // rotation; admission does not resample a new rail heading.
                var logical=LogicalBogiesFor(car);
                int localIndex=Enumerable.Range(0,logical.Count).Single(i=>ReferenceEquals(car.SourceParts[logical[i]],part));
                if(history.BogieLocal.Count!=logical.Count)throw new InvalidDataException("Bogie effect lost its retained actor rotation.");
                var parent=history.Body.ActorOrientation;
                var local=history.BogieLocal[localIndex];
                matrix=WorldMatrix(NativeBodyOrientation.Multiply(parent,local));
            }
            return new(points[index],matrix);
        }
        int partIndex=SinglePartIndex(car.SourceParts,part);
        bool emitted=Execute(state,_random,Sample,Ground,(index,point)=>
        {
            _emissions.Add(new(car.SourceKey,partIndex,index,point));
            // Original257548 consumes its two shared RNG draws synchronously,
            // immediately after this exact ground-attachment publication.
            Sparks.Emit(car.SourceKey,partIndex,state.OwnerSector,point.Coordinates,(float)world.FrameTime.Seconds);
        });
        if(emitted)_sparkPrevious[(car,part)]=state.RetainedPosition;
    }

    private void EnsureEffects(TrainSim world,TrainVehicle car)
    {
        uint sector=world.NativeBogieEffectSector(car);
        var logical=LogicalBogiesFor(car);
        for(int i=0;i<logical.Count;i++)
        {
            int index=logical[i];
            var part=car.SourceParts[index];if(_sparkPrevious.ContainsKey((car,part)))continue;
            Sparks.EnsureOwner(car.SourceKey,index,sector);_sparkPrevious.Add((car,part),Vector3.Zero);
        }
    }

    /// <summary>54d8c4 ages every live Bogey's FXSpark before its parent
    /// derailed-byte branch. Only the on-track moving branch updates direction
    /// and translates strikes. Derailment keeps its last real source direction;
    /// free-body motion must not drag emitted world sparks with the vehicle.</summary>
    public void Advance(TrainSim world,float dt)
    {
        // QuickDrive may append actual source vehicles after initial binding.
        foreach(var car in NativeSparkSystem.CurrentLiveVehicles((world.NativeWorld??throw new InvalidDataException("Spark owner requires the actual manager roster.")).Managers))
            if(car.SourceGeometry?.Motion.MotionBlockerWord==0)EnsureEffects(world,car);
        foreach(var key in _sparkPrevious.Keys.ToArray())
        {
            var (car,part)=key;
            if(car.SourceGeometry is not { } source||source.Motion.MotionBlockerWord!=0)continue;
            int index=SinglePartIndex(car.SourceParts,part);
            var owner=Sparks.Owners[(car.SourceKey,index)];
            Sparks.AgeOwner(car.SourceKey,index,dt,(float)world.FrameTime.Seconds);
            // TrainCar virtual+164=51e670 reads the actual Derailed byte+9b0.
            // 54d92c bypasses the direction/Translate tail for this branch.
            if(world.DerailState(car).Read()||car.BodyDynamics.Speed==0)continue;
            var route=(world.AuthoredGeometry??throw new InvalidDataException("Spark update has no source route.")).Route.Route;
            Vector3 Sample(float offset)
            {
                var point=route.SamplePoint(NativeTrackTraversal.Advance(route,source.Coordinate,offset).Coordinate).Coordinates;
                int east=(short)point.Sector-(short)owner.Sector,north=(short)(point.Sector>>16)-(short)(owner.Sector>>16);
                return new(point.Position.X+east*720f,point.Position.Y+north*720f,point.Position.Z+0f);
            }
            // Exact source cached BogeySpec half-span is1.8m for this content.
            var front=Sample(part.Offset.Z+NativeSourceVehicleGeometry.CapturedBogieSpan);
            var rear=Sample(part.Offset.Z-NativeSourceVehicleGeometry.CapturedBogieSpan);
            var span=rear-front;float square=span.Y*span.Y;square+=span.X*span.X;square+=span.Z*span.Z;
            if(square<=.1f)continue; // original54e1ac strict squared-length gate
            float inverse=square==0?0:1f/MathF.Sqrt(square);
            var direction=new Vector3((-span.X*inverse)*car.BodyDynamics.Speed,
                (-span.Y*inverse)*car.BodyDynamics.Speed,(-span.Z*inverse)*car.BodyDynamics.Speed);
            var current=Sample(part.Offset.Z);
            Sparks.MoveOwner(car.SourceKey,index,direction,current-_sparkPrevious[key]);
            _sparkPrevious[key]=current;
        }
        DrainEmissions();Sparks.Publish();
    }
    public void Clear()
    {
        foreach(var state in _states.Values){state.EffectPresent=false;state.VehiclePresent=false;}
        _states.Clear();_sparkPrevious.Clear();_logicalBogies.Clear();_emissions.Clear();Sparks.Clear();
    }

    /// <summary>Literal binary32 operation order from 0x54d088, taking actual
    /// projection/attachment owners. Does not normalize sector coordinates:
    /// original point-add0x8643c4 only adds and clears its raw-valid byte.</summary>
    public static bool Execute(State state,Func<float,float,float> random,Func<NativeVehicleTrackPoint> sample,
        Func<int,Attachment?> attachment,Action<int,NativeVehicleTrackPoint> emit)
    {
        if(!state.EffectPresent||!state.VehiclePresent)return false;
        float draw=random(0,1);state.RandomDraws++;
        if(!(draw<BitConverter.UInt32BitsToSingle(0x3e4ccccd)))return false;
        var first=sample().Coordinates;
        int east=(short)first.Sector-(short)state.OwnerSector;
        int north=(short)(first.Sector>>16)-(short)(state.OwnerSector>>16);
        state.RetainedPosition=new(first.Position.X+east*720f,first.Position.Y+north*720f,first.Position.Z+0f);state.Updates++;
        for(int index=0;attachment(index)is { } at;index++)
        {
            var point=sample().Coordinates;var m=at.WorldMatrix;
            if(m.Length!=9)throw new InvalidDataException("A source attachment needs nine world-matrix words.");
            var t=at.Translation;
            float x=t.Y*m[3];x+=t.X*m[0];x+=t.Z*m[6];
            float y=t.Y*m[4];y+=t.X*m[1];y+=t.Z*m[7];
            float z=t.Y*m[5];z+=t.X*m[2];z+=t.Z*m[8];
            emit(index,new(new(point.Sector,new(point.Position.X+-x,point.Position.Y+-y,point.Position.Z+-z)),0));
        }
        return true;
    }

    public static float[] WorldMatrix(Quaternion q)
    {
        var x=NativeActorFrameRotation.Rotate(q,Vector3.UnitX);
        var y=NativeActorFrameRotation.Rotate(q,Vector3.UnitY);
        var z=NativeActorFrameRotation.Rotate(q,Vector3.UnitZ);
        return[x.X,x.Y,x.Z,y.X,y.Y,y.Z,z.X,z.Y,z.Z];
    }
}
