using TrainzLab.Assets;
using OpenTK.Mathematics;
using System.Collections.ObjectModel;

namespace TrainzLab.Engine;

public readonly record struct NativeVehicleRenderInstance(Matrix4 Model,float Opacity);

public sealed partial class Scene
{
    private VehicleBoneCatalogue? _vehicleBones;
    private TrainSim? _vehicleAnimationWorld;
    private VehicleAnimationCatalogue? _vehicleAnimations;
    private NativeVehicleVisibilityCatalogue? _vehicleVisibility;
    private readonly Dictionary<(int Consist,int Vehicle),NativeVehicleAnimationModel> _sceneVehicleAnimations=[];
    private sealed class DirectDriveDrawParent98
    {
        internal Matrix4 Model;
    }
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<ConsistDraw, DirectDriveDrawParent98>
        _directDriveDrawParents98 = new();
    private readonly HashSet<string> _validatedAnimationVehicles=new(StringComparer.Ordinal);
    private sealed record VehicleAnimationAdmission(NativeVehicleAnimationModel Model,
        IReadOnlyList<ConsistPartData> Source,ConsistDraw[] Draws);
    private readonly Dictionary<(int Consist,int Vehicle),VehicleAnimationAdmission> _vehicleAnimationAdmissions=[];
    private sealed class SlotInstancePublication
    {
        internal IReadOnlyList<Matrix4> Local=Array.Empty<Matrix4>();
        internal IReadOnlyList<float>? Opacities;
        internal Matrix4 Primary;internal Vector3 Minimum,Maximum;
        internal IReadOnlyList<NativeVehicleRenderInstance> Render=Array.Empty<NativeVehicleRenderInstance>();
        internal VisualPosePublication? Gpu,ReusableGpu;
        internal Matrix4[] CpuWorlds=[];internal NativeVehicleRenderInstance[] CpuRender=[];
        internal IReadOnlyList<Matrix4> WorldView=Array.Empty<Matrix4>();
    }
    private readonly Dictionary<ConsistDraw,SlotInstancePublication> _slotInstancePublications=[];
    private bool _gpuPoseConsumerAvailable;
    internal void SetGpuPoseConsumer(bool available)=>_gpuPoseConsumerAvailable=available;
    private bool CanPublishGpuPose(ConsistDraw draw,IReadOnlyList<Matrix4>? poses,IReadOnlyList<float>? alpha)
    {
        if(!_gpuPoseConsumerAvailable||draw.Material.Blend||poses is null||poses.Count<1||poses.Count>128||
            poses.GetType()!=typeof(ReadOnlyCollection<Matrix4>))return false;
        if(alpha is null)return true;
        if(alpha.GetType()!=typeof(ReadOnlyCollection<float>)||alpha.Count!=poses.Count)return false;
        for(int i=0;i<alpha.Count;i++)if(alpha[i]!=1)return false;
        return true;
    }
    internal void AppendGpuVisualPoses(GpuVisualPoseBatch batch)
    {
        foreach(var pair in _slotInstancePublications)
            if(pair.Value.Gpu is {} gpu&&!pair.Key.Hidden&&!pair.Key.Material.Blend)
                batch.Add(pair.Key,gpu);
    }

    public void BindVehicleAnimations(TrainSim world)
    {
        if(ReferenceEquals(_vehicleAnimationWorld,world))return;
        UnbindVehicleAnimations();
        var resources = PreparedGeometry97f11.DriverAnimationResources(Assets);
        _vehicleAnimations ??= resources.Animations;
        _vehicleVisibility ??= resources.Visibility;
        world.ConfigureVehicleAnimations(_vehicleAnimations,_vehicleVisibility);_vehicleAnimationWorld=world;
    }
    /// <summary>GL thread only. CPU meshes, queued uploads, hidden source
    /// parts and a saved flag never imply resource completion. Every actual
    /// required mesh, material and authored texture must exist in this Scene.</summary>
    public void PollVehicleAnimationResources()
    {
        if(_vehicleAnimationWorld is not {} world||_vehicleAnimations is not {} catalogue)return;
        foreach(var pair in world.NativeVehicleAnimations)
        {
            var car=pair.Key;var model=pair.Value;int ci=car.SourceConsistIndex,vi=car.SourceVehicleIndex;
            if((uint)ci>=(uint)Consists.Count||(uint)vi>=(uint)Consists[ci].VehicleCount)
            { model.ReleaseResources("Actual Scene vehicle is absent.");continue; }
            var group=Consists[ci];var source=ConsistSource(ci).Vehicles[vi];int start=group.VehiclePartStarts[vi],count=group.VehiclePartCounts[vi];
            var key=(ci,vi);
            VehicleAnimationAdmission? prior=null;
            bool cached=model.Ready&&_vehicleAnimationAdmissions.TryGetValue(key,out prior)&&
                ReferenceEquals(prior.Model,model)&&ReferenceEquals(prior.Source,source.Parts)&&prior.Draws.Length==count;
            if(cached)
                for(int i=0;i<count;i++)
                    if(!ReferenceEquals(prior!.Draws[i],group.Parts[start+i])){cached=false;break;}
            if(!cached)
            {
                catalogue.ValidateParts(model.Definition,source.Parts,
                    _validatedAnimationVehicles.Contains(model.Definition.Kuid)?null:Assets.Meshes);
                _validatedAnimationVehicles.Add(model.Definition.Kuid);
                bool ready=count==model.Definition.Parts.Count;
                for(int i=0;ready&&i<count;i++)
                {
                    var draw=group.Parts[start+i];var spec=Assets.Materials[draw.Material.Id];
                    ready=draw.Mesh.IsGpuResident;
                    if(spec.Texture is {} required)
                        ready&=Assets.Textures.ContainsKey(required)&&draw.OriginalMaterial98.Texture is {IsGpuResident:true};
                }
                if(!ready){model.ReleaseResources("Required PC mesh or authored texture is not GPU-resident.");_vehicleAnimationAdmissions.Remove(key);continue;}
                _vehicleAnimationAdmissions[key]=new(model,source.Parts,group.Parts.GetRange(start,count).ToArray());
                _sceneVehicleAnimations[key]=model;model.AdmitResources();
            }
            if(!cached||model.Visibility is {HasPendingResources:true})
            {
                // Keep the delegate closure inside the invalidation branch;
                // ordinary render-only polls do not allocate a per-car one.
                var resourceGroup=group;int resourceStart=start,resourceCount=count;
                model.PollMeshVisibilityResources(i=>
                {
                    if((uint)i>=(uint)resourceCount)return false;
                    var draw=resourceGroup.Parts[resourceStart+i];var spec=Assets.Materials[draw.Material.Id];
                    return draw.Mesh.IsGpuResident&&(spec.Texture is not {} texture||
                        Assets.Textures.ContainsKey(texture)&&draw.Material.Texture is {IsGpuResident:true});
                });
            }
            // Preserve the current physical body/bogie transform, including
            // paused scenes. Only this occurrence's bone matrix is replaced.
            for(int i=0;i<count;i++)
            {
                var draw=group.Parts[start+i];Matrix4 next=model.PartPose(i)??source.Parts[i].BoneMatrix;
                if(next!=draw.BoneMatrix)
                {
                    // 0x9f508c composes the current bone with its actual attachment parent.
                    // Recovering the parent from consecutive wheel/rod poses rounds it again
                    // on every frame where the physical actor did not need publication.
                    Matrix4 parent;
                    bool directDrive = model.IsDirectDriveBogiePart98(i);
                    if (directDrive &&
                        _directDriveDrawParents98.TryGetValue(draw, out var attachmentParent) &&
                        draw.Model == draw.BoneMatrix * attachmentParent.Model)
                        parent = attachmentParent.Model;
                    else if (directDrive &&
                        _nativeActorGeometry83.TryGetValue(key, out var geometry) && geometry.Bogies.Length == count &&
                        draw.Model == draw.BoneMatrix * geometry.Bogies[i])
                    {
                        // A parked actor can have published before its animation was first admitted.
                        parent = geometry.Bogies[i];
                        _directDriveDrawParents98.GetValue(draw, static _ => new()).Model = parent;
                    }
                    else parent = draw.BoneMatrix.Inverted() * draw.Model;
                    draw.BoneMatrix=next;draw.Model=next*parent;
                    if(!CanPublishGpuPose(draw,model.PartInstancePoses(i),model.PartInstanceOpacities(i)))
                        (draw.WorldMin,draw.WorldMax)=TransformAabb(draw.LocalMin,draw.LocalMax,draw.Model);
                }
                PublishVehicleAnimationInstances(ci,vi,i,draw);
            }
        }
    }
    internal sealed record CustomBogieDraw98(ConsistDraw Draw, CustomBogieWheels98.Piece Piece);
    private readonly Dictionary<int, CustomBogieDraw98[]?> _customBogieDraws98 = [];

    internal CustomBogieDraw98[]? CustomBogieDraws(ConsistDraw original)
    {
        int id = original.StockMeshId98;
        if (!CustomBogieWheels98.Contains(id)) return null;
        if (!_customBogieDraws98.TryGetValue(id, out var wheels))
        {
            var source = Assets.Meshes[id];
            var pieces = CustomBogieWheels98.Split(id, source);
            wheels = pieces?.Select(piece =>
            {
                var data = new MeshData { Name = source.Name, Vertices = source.Vertices, Indices = piece.Indices };
                Mesh mesh = _stockBump98?.CreateMesh(id, data) ?? Mesh.Create(source.Vertices, piece.Indices,
                    MeshData.VertexStrideFloats, OpenTK.Graphics.OpenGL4.PrimitiveType.Triangles);
                var draw = new ConsistDraw
                {
                    Mesh = mesh, Material = original.Material, Model = Matrix4.Identity,
                    Name = original.Name, IsBogey = true, LocalModel = Matrix4.Identity,
                    LocalMin = source.AabbMin, LocalMax = source.AabbMax,
                    WorldMin = source.AabbMin, WorldMax = source.AabbMax,
                };
                return new CustomBogieDraw98(draw, piece);
            }).ToArray();
            _customBogieDraws98.Add(id, wheels);
        }
        return wheels;
    }

    public NativeVehicleAnimationModel? VehicleAnimationState(int consist,int vehicle)
        =>_sceneVehicleAnimations.GetValueOrDefault((consist,vehicle));
    /// <summary>Renderer consumption of immutable per-occurrence opacity.
    /// Null preserves an ordinary draw; an empty list hides the source slot.</summary>
    public IReadOnlyList<NativeVehicleRenderInstance>? VehicleAnimationDrawInstances(ConsistDraw draw)
        =>_slotInstancePublications.GetValueOrDefault(draw)?.Render ??
            (draw.QueueInstanceCargo98 ? Array.Empty<NativeVehicleRenderInstance>() : null);
    private Matrix4 VehicleAnimationBone(int consist,int vehicle,int part,Matrix4 fallback)
        =>_sceneVehicleAnimations.TryGetValue((consist,vehicle),out var model)&&model.PartPose(part) is {} matrix?matrix:fallback;
    /// <summary>All source mesh-table instances move with the physical actor,
    /// including frames where their local animation pose stays unchanged.</summary>
    private void PublishVehicleAnimationInstances(int consist,int vehicle,int part,ConsistDraw draw)
    {
        var animation=_sceneVehicleAnimations.GetValueOrDefault((consist,vehicle));
        var poses=animation?.PartInstancePoses(part);
        var opacities=animation?.PartInstanceOpacities(part);
        if(poses is null){draw.ResolveDeferredBounds();draw.SourceInstanceModels=null;_slotInstancePublications.Remove(draw);return;}
        bool gpuEligible=CanPublishGpuPose(draw,poses,opacities);
        if(_slotInstancePublications.TryGetValue(draw,out var prior)&&ReferenceEquals(prior.Local,poses)&&
            ReferenceEquals(prior.Opacities,opacities)&&prior.Primary==draw.Model&&
            (gpuEligible==(prior.Gpu is not null)))
        {
            if(prior.Gpu is {} gpu)draw.DeferBounds(gpu);
            else{draw.WorldMin=prior.Minimum;draw.WorldMax=prior.Maximum;}
            return;
        }
        Matrix4 parent=draw.BoneMatrix.Inverted()*draw.Model;
        var publication=prior;
        if(publication is null)_slotInstancePublications[draw]=publication=new();
        publication.Local=poses;publication.Opacities=opacities;
        if(gpuEligible)
        {
            var gpu=publication.ReusableGpu??=new VisualPosePublication(poses,parent,draw.LocalMin,draw.LocalMax);
            gpu.Update931(poses,parent,draw.LocalMin,draw.LocalMax);
            draw.SourceInstanceModels=gpu.Worlds;draw.Model=gpu.Primary;draw.DeferBounds(gpu);
            publication.Primary=draw.Model;publication.Minimum=publication.Maximum=default;
            publication.Render=gpu.Render;publication.Gpu=gpu;
            return;
        }
        if(publication.CpuWorlds.Length!=poses.Count)
        {
            publication.CpuWorlds=new Matrix4[poses.Count];publication.CpuRender=new NativeVehicleRenderInstance[poses.Count];
            publication.WorldView=Array.AsReadOnly(publication.CpuWorlds);publication.Render=Array.AsReadOnly(publication.CpuRender);
        }
        else if(publication.Gpu is not null)publication.Render=Array.AsReadOnly(publication.CpuRender);
        publication.Gpu=null;
        var worlds=publication.CpuWorlds;var render=publication.CpuRender;
        Vector3 minimum=new(float.PositiveInfinity),maximum=new(float.NegativeInfinity);
        for(int i=0;i<worlds.Length;i++)
        {
            worlds[i]=poses[i]*parent;var bounds=TransformAabb(draw.LocalMin,draw.LocalMax,worlds[i]);
            render[i]=new(worlds[i],opacities?[i]??1);
            minimum=Vector3.ComponentMin(minimum,bounds.Min);maximum=Vector3.ComponentMax(maximum,bounds.Max);
        }
        draw.SourceInstanceModels=publication.WorldView;
        if(worlds.Length>0){draw.Model=worlds[0];draw.WorldMin=minimum;draw.WorldMax=maximum;}
        publication.Primary=draw.Model;publication.Minimum=draw.WorldMin;publication.Maximum=draw.WorldMax;
    }
    public void UnbindVehicleAnimations()
    {
        foreach(var model in _sceneVehicleAnimations.Values.Distinct())model.ReleaseResources("The actual Scene was unloaded.");
        foreach(var draw in _slotInstancePublications.Keys){draw.ResolveDeferredBounds();draw.SourceInstanceModels=null;}
        _gpuPoseConsumerAvailable=false;
        _slotInstancePublications.Clear();_sceneVehicleAnimations.Clear();_vehicleAnimationAdmissions.Clear();_validatedAnimationVehicles.Clear();
        _directDriveDrawParents98.Clear();_vehicleAnimationWorld=null;
    }
}
