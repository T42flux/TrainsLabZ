using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Actual PC model resource adapter, with original per-physical-bogie
/// scalar and pose operations. Original970248 creates/binds modifiers; the
/// desktop resource admission and fixed-frame scheduler remain explicit adapters.
/// Activation can only be committed by a Scene after all GPU resources exist.</summary>
public sealed partial class NativeVehicleAnimationModel
{
    public sealed class Bogie
    {
        public VehicleAnimationCatalogue.Bogie Definition {get;}
        public NativeKinAnimation? Resource {get;}
        public NativeAnimationState? Animation {get;}
        internal float SignedAnimationDistance { get; }
        internal Bogie(VehicleAnimationCatalogue.Bogie definition, NativeKinAnimation? resource, bool reversed)
        {
            Definition=definition;Resource=resource;
            float distance = definition.AnimationDistance ?? 0f;
            // Bogey::SetReversed at 0x54c464 stores the signed distance used by 0x534f14.
            SignedAnimationDistance = reversed ? -distance : distance;
            if(resource is not null)
            {
                // 189428->96eb6c->970248 sets initial rate0 before the caller
                // enables flags200;54fa30 then sets the actual loop flag1.
                Animation=new(){Rate=0,Flags=0x201,FrameCount=(uint)resource.FrameCount,
                    Duration=resource.Duration,Fps=resource.FramesPerSecond};
            }
        }
    }
    private sealed class Skeleton
    {
        internal readonly VehicleAnimationCatalogue.Model Model;
        internal readonly NativeKinPose[] Rest;
        internal readonly NativeKinPose[][]? Frames;
        internal readonly Dictionary<string,int> Names;
        internal readonly Matrix4[] World;
        private readonly bool _sourceBogieQuaternion;
        private readonly NativeKinAnimation? _pullmanClip98;
        private (bool Animated,uint A,uint B,uint Blend)? _publishedInput98;
        internal Skeleton(VehicleAnimationCatalogue.Model model,NativeKinAnimation? resource,bool sourceBogieQuaternion=false)
        {
            _sourceBogieQuaternion=sourceBogieQuaternion&&resource is not null;
            Model=model;Names=model.Bones.Select((b,i)=>(b.Name,i)).ToDictionary(x=>x.Name,x=>x.i,StringComparer.Ordinal);
            Rest=model.Bones.Select(b=>NativeKinMath.NormalizeV100(b.Translation,b.SourceQuaternion)).ToArray();
            World=new Matrix4[Rest.Length];
            if(resource is null)return;
            if (resource.HasPullmanScale98)
            {
                if (!model.Bones.Select(bone => (bone.Name, bone.Parent)).SequenceEqual(
                    resource.Bones.Select(bone => (bone.Name, bone.Parent))) ||
                    Rest.Where((pose, bone) => pose != resource.Frame(0, bone)).Any())
                    throw new InvalidDataException("The Pullman model skeleton differs from its authored animation bind pose.");
                _pullmanClip98 = resource;
                return;
            }
            Frames=new NativeKinPose[resource.FrameCount][];
            var channels=resource.Bones.Select((b,i)=>(b.Name,i)).ToDictionary(x=>x.Name,x=>x.i,StringComparer.Ordinal);
            for(int f=0;f<Frames.Length;f++)
            {
                // KIN100 normalization already converts the authored inverse
                // quaternion to the native active frame. Retain authored frame
                // order for rods/translations; reversing the whole cycle made
                // wheels look correct while their crank pins moved oppositely.
                int sourceFrame=f;
                Frames[f]=new NativeKinPose[Rest.Length];
                for(int i=0;i<Rest.Length;i++)
                    // 991ba4 matches actual b.* node names, then adjusts each
                    // channel with9919c0 against that model's local rest pose.
                    Frames[f][i]=Model.Bones[i].Name.StartsWith("b.",StringComparison.Ordinal)&&channels.TryGetValue(Model.Bones[i].Name,out int c)
                        ?NativeKinMath.ParentRelative(resource.Frame(sourceFrame,c),Rest[i]):new(Vector3.Zero,Quaternion.Identity);
            }
        }
        internal bool Publish(NativeAnimationState? animation)
        {
            // The rest pose, hierarchy and normalized source frames belong
            // to this skeleton for its whole lifetime. Only this input changes.
            var input = (Frames is not null || _pullmanClip98 is not null) && animation is not null
                ? (true,animation.FrameA,animation.FrameB,BitConverter.SingleToUInt32Bits(animation.Blend))
                : (false,0u,0u,0u);
            if (_publishedInput98 == input) return false;
            for(int i=0;i<Rest.Length;i++)
            {
                NativeKinPose pose=Rest[i];
                if (animation is not null && _pullmanClip98 is not null)
                    pose = _pullmanClip98.SamplePullmanPose98(i, animation);
                else if(animation is not null&&Frames is not null)
                {
                    var delta=NativeKinMath.Sample(Frames[checked((int)animation.FrameA)][i],Frames[checked((int)animation.FrameB)][i],animation.Blend);
                    // 994124 bound ParticleBone/full-weight branch. Scale
                    // channels and partial fade weights are not invented.
                    Vector3 t=NativeKinMath.Rotate(pose.Rotation,delta.Translation);
                    pose=new(new(pose.Translation.X+t.X,pose.Translation.Y+t.Y,pose.Translation.Z+t.Z),NativeKinMath.Multiply(pose.Rotation,delta.Rotation));
                }
                Matrix4 local=_sourceBogieQuaternion?RenderActiveKinMatrix98(pose):RenderMatrix(pose);
                if (animation is not null && _pullmanClip98 is not null)
                {
                    var scale = _pullmanClip98.SamplePullmanScale98(i, animation);
                    local = Matrix4.CreateScale(scale.X, scale.Z, scale.Y) * local;
                }
                World[i]=Model.Bones[i].Parent>=0?local*World[Model.Bones[i].Parent]:local;
            }
            _publishedInput98=input;
            return true;
        }
    }
    private readonly Dictionary<(int Bogie,string Model),Skeleton> _skeletons=[];
    private readonly Dictionary<int,Bogie> _bogies=[];
    private readonly Matrix4?[] _parts;
    private bool _basePartsNeedPublish98 = true;
    private double? _lastClock;
    private readonly bool _customWheelGeometry98;
    private double _customWheelTravel98;
    private float _customWheelSpeed98;
    internal double CustomWheelTravel98 => Ready ? _customWheelTravel98 : 0;
    public VehicleAnimationCatalogue.Vehicle Definition {get;}
    public IReadOnlyDictionary<int,Bogie> Bogies=>_bogies;
    public NativeMeshActivationState Activation {get;}=new();
    public bool Ready=>(Activation.Flags&4)!=0;
    internal (float Cycle, float Speed) SmokeCycle98 { get; private set; } = (float.NaN, float.NaN);
    public long Updates {get;private set;}
    public long PosePublications {get;private set;}
    public int ResourceNotifications {get;private set;}
    public Action<byte>? ActivationChanged {get;set;}
    /// <summary>Original modifier record publication at the fixed-frame phase.
    /// A null slot identifies a physical bogie, not a mesh-table name. Consumers
    /// retain distinct source types; this is not a converted GSL message.</summary>
    public readonly record struct AnimationEvent(string? Slot,string? Name,uint Type,uint Frame);
    public Action<AnimationEvent>? EventPublished {get;set;}
    public string ReadinessReason {get;private set;}="Scene resources have not been admitted.";

    public NativeVehicleAnimationModel(VehicleAnimationCatalogue catalogue,VehicleAnimationCatalogue.Vehicle definition)
        :this(catalogue,definition,null){}
    public NativeVehicleAnimationModel(VehicleAnimationCatalogue catalogue, VehicleAnimationCatalogue.Vehicle definition,
        NativeVehicleVisibilityCatalogue? visibility)
        : this(catalogue, definition, visibility, null) {}

    public NativeVehicleAnimationModel(VehicleAnimationCatalogue catalogue, VehicleAnimationCatalogue.Vehicle definition,
        NativeVehicleVisibilityCatalogue? visibility, IReadOnlyList<ConsistPartData>? sourceParts)
    {
        Definition=definition;_parts=new Matrix4?[definition.Parts.Count];
        foreach (var b in definition.Bogies)
        {
            // The stock export encodes the authored reverse flag as the physical half turn.
            bool reversed = sourceParts is not null && sourceParts[b.Parts[0]].YawDeg == 180f;
            _bogies.Add(b.Ordinal, new(b, b.Animation is { } key ? catalogue.Animations[key] : null, reversed));
        }
        foreach(var part in definition.Parts)
        {
            var key=(part.BogieOrdinal,part.Model);
            if(!_skeletons.ContainsKey(key))
                _skeletons.Add(key,new(catalogue.Models[part.Model],_bogies.GetValueOrDefault(part.BogieOrdinal)?.Resource,true));
        }
        _customWheelGeometry98 = definition.Parts.Any(part => part.Bogey && part.Parent is null &&
            _bogies[part.BogieOrdinal].Resource is null && CustomBogieWheels98.Contains(part.MeshId));
        ConfigureMeshSlots(catalogue);
        ConfigureCargoQueues();
        ConfigureVisibility(visibility);
    }
    /// <summary>Called only after the Scene checked every required mesh and
    /// authored texture on the GL thread. The entry acquisition has already
    /// happened in the PC loader; no native task or invented entry flags exist.</summary>
    public void AdmitResources()
    {
        if(Ready)return;
        NativeMeshActivation.Enable(Activation,value=>{ResourceNotifications+=value;ActivationChanged?.Invoke(Activation.Flags);},
            _=>throw new InvalidOperationException("No native mesh task entries are fabricated by the PC adapter."));
        ReadinessReason="All original occurrence geometry and required PC GPU resources are admitted.";
        if(_visibility is null)AdmitMeshSlots();else _visibilityNeedsAdmission=true;
        if(_visibility is null)AdmitCargoQueues();
        PublishPose();
    }
    public void ReleaseResources(string reason)
    {
        ReadinessReason=reason;_visibilityNeedsAdmission=false;
        if(_visibility is null)ReleaseMeshSlots();else _visibility.Unload();
        if(!Ready)return;
        NativeMeshActivation.Disable(Activation,value=>{ResourceNotifications+=value;ActivationChanged?.Invoke(Activation.Flags);},
            (_,_,_)=>throw new InvalidOperationException("No native mesh task entries are fabricated by the PC adapter."));
        // Scene/GPU lifetime does not rewind the logical fixed-frame owner.
        // A new simulation world creates a new model; reacquiring this one
        // must not turn its saved last-clock into a fresh update opportunity.
        _customWheelSpeed98 = 0;
        _basePartsNeedPublish98 = true;
        Array.Clear(_parts);_slotPartInstances.Clear();_slotPartAlphas.Clear();
    }
    public void PublishControls(uint mode,float wheelAngle,float speed)
    {
        if(!Ready)return;
        if (_customWheelGeometry98) _customWheelSpeed98 = float.IsFinite(speed) ? speed : 0;
        Bogie? firstAnimated = null;
        float directDriveDistance = 0;
        foreach (var bogie in _bogies.Values)
        {
            if (bogie.Animation is { } animation)
            {
                NativeBogieAnimation.Publish(animation, bogie.Definition.DirectDrive,
                    bogie.SignedAnimationDistance, mode, wheelAngle, speed);
                firstAnimated ??= bogie;
            }
            if (bogie.Definition.DirectDrive != 0 && bogie.Definition.AnimationDistance is > 0)
                directDriveDistance = bogie.Definition.AnimationDistance.Value;
        }
        // 0x534f14 publishes the supplied wheel angle and speed / animdist for
        // direct-drive bogies. Otherwise it reads the first live animation.
        if (directDriveDistance > 0)
        {
            float phase = wheelAngle / NativeBogieAnimation.TwoPi;
            float cycle = phase > 1 ? 1 : phase >= 0 ? phase : 0;
            SmokeCycle98 = (cycle, MathF.Abs(speed) / directDriveDistance);
        }
        else if (firstAnimated?.Animation is { } current)
            SmokeCycle98 = (current.Phase, MathF.Abs(current.Rate));
    }
    /// <summary>Explicit desktop task-phase adapter: once per committed
    /// simulation clock. Render-only320Hz polling does not advance clocks.</summary>
    public void Advance(double clock,float dt,bool publishPose97f8=true)
    {
        if (!AdvanceTimeline98(clock,dt)) return;
        if (publishPose97f8) PublishPose();
        Updates++;
    }

    internal bool AdvanceTimeline98(double clock,float dt)
    {
        if(!Ready)return false;
        if(!double.IsFinite(clock)||!float.IsFinite(dt)||dt<0)throw new ArgumentOutOfRangeException(nameof(clock));
        if(_lastClock is {} previous&&clock<=previous)return false;
        _lastClock=clock;
        if (_customWheelGeometry98) _customWheelTravel98 += _customWheelSpeed98 * (double)dt;
        foreach(var bogie in _bogies.Values)
            if(bogie.Animation is {} animation)
            {
                if(EventPublished is null)animation.Advance(dt,static _=>{});
                else animation.Advance(dt, (Owner: this, Resource: bogie.Resource!, Animation: animation),
                    static (source, frame) => source.Owner.PublishAnimationEvents(source.Resource, null, source.Animation, frame));
            }
        AdvanceMeshSlots(dt);
        return true;
    }
    private void PublishAnimationEvents(NativeKinAnimation resource,string? slot,
        NativeAnimationState animation,NativeAnimationState.Publication publication)
    {
        if(EventPublished is not {} publish)return;
        NativeAnimationEvents.Publish(animation,resource.Events,publication.Previous,publication.FrameA,publication.Loops,
            e=>publish(new(slot,e.Name,e.Type,e.Frame)));
    }
    public void PublishPose()
    {
        if(!Ready)return;
        ComputeSkeletonPoses98();
        CommitSkeletonPoses98();
    }

    // Only per-model scratch matrices are written here. Frame callbacks,
    // visibility, part slots and externally visible counters stay ordered.
    internal void ComputeSkeletonPoses98()
    {
        foreach(var item in _skeletons)
            _basePartsNeedPublish98 |= item.Value.Publish(_bogies.GetValueOrDefault(item.Key.Bogie)?.Animation);
        foreach(var slot in _meshSlots.Values) slot.Publish();
    }

    internal void FinishPreparedAdvance98()
    {
        CommitSkeletonPoses98();
        Updates++;
    }

    private void CommitSkeletonPoses98()
    {
        PosePublications++;
        // Slot and visibility publication can replace a primary matrix.
        // Restore their base on every pass, even when no bone input changed.
        if (_basePartsNeedPublish98 || _meshSlots.Count != 0 || _visibility is not null)
        {
            var parts = Definition.Parts;
            for (int index = 0; index < parts.Count; index++)
            {
                var part = parts[index];
                if (part.Parent is null)
                {
                    _parts[part.Ordinal] = null;
                    continue;
                }
                var skeleton = _skeletons[(part.BogieOrdinal, part.Model)];
                Matrix4 world = skeleton.World[skeleton.Names[part.Parent]];
                _parts[part.Ordinal] = part.GeometryToBone is { } local ? local * world : world;
            }
            _basePartsNeedPublish98 = false;
        }
        PublishMeshSlotPoses();
    }
    public Matrix4? PartPose(int ordinal) => !Ready ? null :
        _cargoInstancePoses.TryGetValue(ordinal, out var cargo) ?
            cargo.Count == 0 ? Matrix4.Identity : cargo[0] : _parts[ordinal];
    internal bool IsDirectDriveBogiePart98(int ordinal)
        => _bogies.TryGetValue(Definition.Parts[ordinal].BogieOrdinal, out var bogie) &&
            bogie.Definition.DirectDrive != 0 && bogie.Animation is not null;
    internal static Matrix4 RenderActiveKinMatrix98(NativeKinPose pose)
    {
        // Original99b338 normalizes/conjugates KIN100 storage. This is already
        // the active native quaternion; the same XYZ -> GL(x,z,-y) basis maps
        // both its rotation and the authored rod/crank translation coherently.
        Quaternion q=pose.Rotation;
        Vector3 x=NativeKinMath.Rotate(q,Vector3.UnitX),y=NativeKinMath.Rotate(q,Vector3.UnitY),z=NativeKinMath.Rotate(q,Vector3.UnitZ);
        return VehicleBoneCatalogue.ToRenderMatrix(pose.Translation,x.X,y.X,z.X,x.Y,y.Y,z.Y,x.Z,y.Z,z.Z);
    }
    public static Matrix4 RenderMatrix(NativeKinPose pose)
    {
        // Native storage conjugates the source XYZ quaternion. Render basis
        // converts native column XYZ to the catalogue row GL(x,z,-y) frame.
        Quaternion q=new(-pose.Rotation.X,-pose.Rotation.Y,-pose.Rotation.Z,pose.Rotation.W);
        Vector3 x=NativeKinMath.Rotate(q,Vector3.UnitX),y=NativeKinMath.Rotate(q,Vector3.UnitY),z=NativeKinMath.Rotate(q,Vector3.UnitZ);
        return VehicleBoneCatalogue.ToRenderMatrix(pose.Translation,x.X,y.X,z.X,x.Y,y.Y,z.Y,x.Z,y.Z,z.Z);
    }
}
