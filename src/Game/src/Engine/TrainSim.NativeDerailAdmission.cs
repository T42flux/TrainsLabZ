using System.Buffers.Binary;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    private readonly Dictionary<TrainVehicle,NativeTraversalFailureOwner> _derailAdmissions=[];
    private Action<TrainVehicle,ConsistPartData>? _derailBogieTransition;
    private Action<TrainVehicle>? _derailRampingReset;
    private readonly Dictionary<NativeTrackObjectRegistry,uint> _derailRegistryTokens=[];
    private uint _nextDerailRegistryToken=1;
    private int _derailNameLeases;
    private readonly HashSet<string> _nativeDetachedRestore=[];
    public int NativeDerailNameLeases=>_derailNameLeases;
    public string LastNativeDerailManagerName { get; private set; }="";
    public int NativeDerailAdmissions { get; private set; }

    /// <summary>Prevalidate detached saved owners before any registry is built.
    /// Shape services must already be bound, but no rigid owner is committed here.</summary>
    public void StageNativeDetachedRestore(SnapshotNativeContinuation restored)
    {
        ArgumentNullException.ThrowIfNull(restored);
        if(NativeWorld is not null)throw new InvalidOperationException("Detached restore must be staged before world composition.");
        var cars=Trains.SelectMany(t=>t.Vehicles).ToDictionary(c=>c.SourceKey,StringComparer.Ordinal);
        if(restored.Vehicles is null||restored.Vehicles.Count!=cars.Count||
            restored.Vehicles.Any(r=>r is null)||restored.Vehicles.Select(r=>r.Id).Distinct(StringComparer.Ordinal).Count()!=cars.Count||
            restored.Vehicles.Any(r=>!cars.ContainsKey(r.Id)))
            throw new InvalidDataException("Detached restore vehicle population/identity differs from source.");
        var staged=new HashSet<string>(StringComparer.Ordinal);
        foreach(var row in restored.Vehicles)
        {
            if(row.Derailed>1||row.Coordinate is null)throw new InvalidDataException("Invalid saved derail state.");
            bool cleared=row.Coordinate.Edge==-1&&BitConverter.SingleToUInt32Bits(row.Coordinate.Distance)==0&&!row.Coordinate.Flipped;
            if(row.Derailed==0)
            {
                if(row.OffTrack is not null||cleared)throw new InvalidDataException("A detached rigid actor lacks saved admission.");
                if(row.RigidHistory is not null)ValidateNativeRigidHistory(cars[row.Id],row.RigidHistory);
                continue;
            }
            if(!cleared)throw new InvalidDataException("Saved derailed owner retained a live rail coordinate.");
            if(row.RigidHistory is not null)
            {
                ValidateNativeRigidHistory(cars[row.Id],row.RigidHistory);
                if(row.RigidHistory.Restore().BogieLocal.Count!=NativeBogieGroundTransition.LogicalBogies(cars[row.Id].SourceParts).Count)
                    throw new InvalidDataException("Saved admitted owner lacks its source local bogie rotations.");
            }
            else if(row.OffTrack is not null)ValidateNativeOffTrack(cars[row.Id],row.OffTrack);
            else throw new InvalidDataException("Saved detached owner has no rigid state.");
            staged.Add(row.Id);
        }
        _nativeDetachedRestore.Clear();_nativeDetachedRestore.UnionWith(staged);
    }

    public bool NativeDetachedRestoreAdmitted(TrainVehicle car)
    {
        if(car.SourceGeometry is not{}source||source.Coordinate.Edge!=-1||
            BitConverter.SingleToUInt32Bits(source.Coordinate.Distance)!=0||source.Coordinate.Flipped)return false;
        // Registry rebuilds also happen after LIVE split/merge. A saved-detached
        // admission is sufficient during cold composition, but is not the only
        // real owner of an off-track actor. Keep that validated legacy path.
        if(_nativeDetachedRestore.Contains(car.SourceKey))return true;
        // A completed 0x53a714 transition has removed the registration, cleared
        // the shared coordinate and retained this car's exact rigid body. Merely
        // setting a derail byte or an invalid edge is not an admission token.
        return _derailAdmissions.TryGetValue(car,out var admission)&&
            admission.State.Derailed==1&&admission.State.Registry==0&&admission.RegisteredNode==0&&
            admission.State.Handle==uint.MaxValue&&admission.State.DistanceBits==0&&admission.State.Facing==0&&
            ReferenceEquals(admission.State.GeometryCacheOwner,source.State)&&
            _nativeOffTrack.TryGetValue(car,out var body)&&
            _nativeRigidHistory.TryGetValue(car,out var history)&&ReferenceEquals(history.Body,body);
    }

    /// <summary>Bind real bogie FXSpark transition and engine-only ramping
    /// reset owners. Neither service is optional or replaced with an empty action.</summary>
    public void BindNativeDerailAdmission(Action<TrainVehicle,ConsistPartData> bogieTransition,
        Action<TrainVehicle> rampingReset)
    {
        ArgumentNullException.ThrowIfNull(bogieTransition);ArgumentNullException.ThrowIfNull(rampingReset);
        if(_derailBogieTransition is not null)throw new InvalidOperationException("Derail admission is already bound.");
        _derailBogieTransition=bogieTransition;_derailRampingReset=rampingReset;
    }

    /// <summary>Actual 0x53a714 admission for a world-owned vehicle. The optional
    /// requester is the real world permission object, a pointer-identity adapter,
    /// never an asset/object-pool identity. Movement supplies null and force0.</summary>
    public bool TryNativeDerailAdmission(TrainVehicle car,uint force=0,NativeWorldPermission? requester=null)
    {
        if(_derailBogieTransition is null||_derailRampingReset is null)
            throw new InvalidOperationException("Derail admission's bogie/ramping owners are not bound.");
        var source=ManagerSourceOwner(car);var geometry=source.Geometry;var state=source.Failure;
        // +0xb30 is the real movement/lifecycle store. The historical failure
        // view did not alias it; never admit a retired/blocked source vehicle.
        if(geometry.Motion.MotionBlockerWord!=0||state.Blocker!=0||state.Derailed!=0)return false;
        if(!_carRegistries.TryGetValue(car,out var registry)||!registry.Entries.TryGetValue(car.SourceKey,out var entry))
            throw new InvalidDataException("Derail admission has no current source registry owner: "+car.SourceKey);
        // Establish the native admission predicate before publishing the adapter
        // views below. A refusal must not change even their retained mirrors.
        NativeTraversalFailure.Track? track=null;
        if(force==0&&entry.HasRegistry)
        {
            uint handle=unchecked((uint)geometry.Coordinate.Edge);
            var gates=_stretchGates??throw new InvalidOperationException("Source track protection is not bound.");
            if(!gates.HasHandle(handle))throw new InvalidDataException("Track protection has no source handle.");
            float gate=gates.Gate(handle);track=new(gate,gate<0?1u:0u);
        }
        uint requesterToken=ReferenceEquals(requester,_worldPermission)?1u:0u;
        if(!NativeTraversalFailure.Admit(state.Blocker,state.Derailed,
            new(1,_worldPermission.Active,_worldPermission.Unrestricted),requesterToken,force,entry.HasRegistry?1u:0u,track))return false;
        BootstrapNativeBogieHistory(car);
        if(!_derailAdmissions.TryGetValue(car,out var owner))
        {
            var registration=NativeSourceRegistryFactory.RegistrationOwner(registry);
            var coordinate=new DerailCoordinateServices(this,car,registry,registration);
            owner=new(state,geometry,entry.Registered is int node?checked((uint)node+1):0,
                new NativeTraversalFailureOwner.Services
                {
                    Permission=()=>new NativeTraversalFailure.Permission(1,_worldPermission.Active,_worldPermission.Unrestricted),
                    Track=(domain,handle)=>
                    {
                        if(domain==0||handle>int.MaxValue||!registry.Nodes.ContainsKey((int)handle))return null;
                        var gates=_stretchGates??throw new InvalidOperationException("Source track protection is not bound.");
                        if(!gates.HasHandle(handle))throw new InvalidDataException("Track protection has no source handle.");
                        float gate=gates.Gate(handle);return new(gate,gate<0?1u:0u);
                    },
                    ManagerContext=()=>DerailManagerName(car),
                    Position=(_,_,_,_)=>NativeTraversalFailureOwner.EncodePosition(
                        AuthoredGeometry!.Geometry.Point(geometry,NativeVehiclePoint.Centre)),
                    Attachments=()=>NativeBogieGroundTransition.LogicalBogies(car.SourceParts)
                        .Select(i=>checked((uint)i+1)).ToArray(),
                    AttachmentReceiver=id=>_derailBogieTransition(car,car.SourceParts[checked((int)id-1)]),
                    Sender=()=>VehicleMessageEndpoint(car).Sender,Destination=()=>0,
                    OptionalReceiver=()=>_derailRampingReset(car),Coordinate=coordinate
                });
            _derailAdmissions.Add(car,owner);
        }
        if(!_derailRegistryTokens.TryGetValue(registry,out uint token))
        {
            token=_nextDerailRegistryToken++;
            if(token==0)throw new InvalidOperationException("Registry-domain tokens exhausted.");
            _derailRegistryTokens.Add(registry,token);
        }
        owner.PublishSourceCoordinate(entry.HasRegistry?token:0,
            entry.Registered is int registered?checked((uint)registered+1):0,geometry.Coordinate.Flipped?(byte)1:(byte)0);
        var history=EnsureNativeRigidHistory(car);var q=history.Body.ActorOrientation;
        state.Orientation=[Bits(q.X),Bits(q.Y),Bits(q.Z),Bits(q.W)];
        state.OptionalReceiver=_secondPostInputs?.EngineStarted?.Invoke(car)
            ??throw new InvalidOperationException("The source ramping-sound flag is not bound.");
        // +0xabc is the current track owner. The token is in a private pointer
        // adapter domain; source handles/content identities remain unchanged.
        state.AttachmentMode=entry.HasRegistry?checked((uint)geometry.Coordinate.Edge+1):0;
        bool admitted=owner.Execute(force,requesterToken);
        if(!admitted)return false;
        float F(int offset)=>BitConverter.UInt32BitsToSingle(BinaryPrimitives.ReadUInt32LittleEndian(state.RetainedPosition.AsSpan(offset,4)));
        var retained=new NativeSectorPoint(BinaryPrimitives.ReadUInt32LittleEndian(state.RetainedPosition),new(F(4),F(8),F(12)));
        var orientation=new Quaternion(Float(state.RetainedOrientation[0]),Float(state.RetainedOrientation[1]),Float(state.RetainedOrientation[2]),Float(state.RetainedOrientation[3]));
        EnterNativeOffTrack(car,retained,orientation);NativeDerailAdmissions++;return true;
    }

    private static uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);
    private static float Float(uint word)=>BitConverter.UInt32BitsToSingle(word);

    private IDisposable DerailManagerName(TrainVehicle car)
    {
        object? manager=ManagerOfCar(car);Train? train=manager as Train??(manager as NativeManagerClone)?.Source;
        string name=train?.Driver?.Name??train?.Name??"";
        LastNativeDerailManagerName=name;_derailNameLeases++;
        return new DerailNameLease(this,name);
    }
    private sealed class DerailNameLease(TrainSim owner,string name):IDisposable
    {
        private TrainSim? owner=owner;private string? value=name;
        public void Dispose(){if(owner is not { } current)return;owner=null;value=null;current._derailNameLeases--;}
    }

    /// <summary>The complete detached coordinate branch of 0x4b9788/0x4b9cfc.
    /// Nonzero coordinate publications belong to the existing source mover.</summary>
    private sealed class DerailCoordinateServices(TrainSim world,TrainVehicle car,NativeTrackObjectRegistry registry,
        NativeSourceRegistryFactory.RegistrationServices registration):NativeTraversalCoordinate.IServices
    {
        private NativeTrackObjectRegistry.Entry Entry=>registry.Entries[car.SourceKey];
        private int? removedNode83;
        public bool NormalizeEnabled=>true;
        public void Normalize(NativeTraversalFailure.State state)
        {if(state.Registry!=0)throw new InvalidOperationException("Derail coordinate service only clears the rail owner.");}
        public uint Lookup(uint domain,uint handle)=>handle<=int.MaxValue&&registry.Nodes.ContainsKey((int)handle)?handle+1:0;
        public void Remove(uint node)
        {
            removedNode83=Entry.Registered;
            registration.Phase(car.SourceKey,"remove");registry.Remove(checked((int)node-1),car.SourceKey,registration.Context);
            Entry.Registered=null;Entry.HasRegistry=false;Entry.Coordinate=car.SourceGeometry!.Coordinate;
        }
        public void Insert(uint node)=>throw new InvalidOperationException("A cleared derail coordinate cannot insert a track node.");
        public void Notify()
        {
            Entry.HasRegistry=false;Entry.Registered=null;Entry.Coordinate=car.SourceGeometry!.Coordinate;
            registration.Phase(car.SourceKey,"notify");registration.Notify(car.SourceKey);
            // Real detached SetCoordinate does not call the mover's normal
            // RegisterCoordinate callback. Mirror its already-cleared entry
            // and old-context/object changes; the rigid actor still exists.
            world.PublishSignalQueryCoordinate83(car,Entry);
            world.PublishRegistryCoordinateNotifications83(car,removedNode83,null);
            removedNode83=null;
        }
        public void AttachedPlacement()=>throw new InvalidOperationException("A detached coordinate cannot acquire rail placement.");
    }
}
