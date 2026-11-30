using System.Collections.ObjectModel;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed record QuickDriveSavedVehicle(string Kuid, bool Facing)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? LocalModelSha256 { get; init; }
}
public sealed record QuickDriveSavedConsist(string Kuid, string Name,
    IReadOnlyList<QuickDriveSavedVehicle> Vehicles, string SourceSha256,int SurveyorOrder=-1);

/// <summary>Original kind=consist assets, with KUID/order/car-dir preserved.
/// These are saved templates, not copies of the active train's live state.</summary>
public static class QuickDriveConsistCatalog
{
    public static IReadOnlyList<QuickDriveSavedConsist> Load(string path)
    {
        using var doc=JsonDocument.Parse(File.ReadAllBytes(path));
        if(doc.RootElement.GetProperty("schema").GetString()!="original-quickdrive-consists/1")
            throw new InvalidDataException("Unsupported original consist catalog.");
        var rows=new List<QuickDriveSavedConsist>();
        foreach(var row in doc.RootElement.GetProperty("consists").EnumerateArray())
        {
            string key=row.GetProperty("kuid").GetString()??"",name=row.GetProperty("name").GetString()??"";
            string sha=row.GetProperty("sourceSha256").GetString()??"";
            if(key.Length is 0 or >256||name.Length is 0 or >512||sha.Length!=64||sha.Any(c=>!Uri.IsHexDigit(c)))
                throw new InvalidDataException("Consist catalog lacks original identity/name/hash.");
            var cars=row.GetProperty("vehicles").EnumerateArray().Select(v=>new QuickDriveSavedVehicle(
                v.GetProperty("kuid").GetString()??"",v.GetProperty("facing").GetBoolean())).ToArray();
            if(cars.Length is 0 or >4096||cars.Any(c=>c.Kuid.Length is 0 or >256))
                throw new InvalidDataException("Invalid original consist vehicle list.");
            rows.Add(new(key,name,Array.AsReadOnly(cars),sha));
        }
        if(rows.Select(r=>r.Kuid).Distinct(StringComparer.Ordinal).Count()!=rows.Count)
            throw new InvalidDataException("Duplicate original consist asset identity.");
        if(doc.RootElement.TryGetProperty("nativeSurveyorQuery",out var query))
        {
            if(query.GetProperty("nativeSha256").GetString()!="c4f0d3215ef3c10fd2ee817b425ff8403793fe24b59e8b764091ba8d14527a66"||
                query.GetProperty("entryPointNative").GetString()!="0x44e11c")
                throw new InvalidDataException("Unknown original Surveyor consist query identity.");
            var ids=query.GetProperty("resultKuids").EnumerateArray().Select(e=>e.GetString()??"").ToArray();
            var installed=rows.Select(r=>r.Kuid).ToHashSet(StringComparer.Ordinal);
            if(ids.Length==0||ids.Distinct(StringComparer.Ordinal).Count()!=ids.Length||ids.Any(id=>!installed.Contains(id)))
                throw new InvalidDataException("Invalid native Surveyor query membership/order.");
            rows=rows.Select(row=>row with{SurveyorOrder=Array.IndexOf(ids,row.Kuid)}).ToList();
        }
        return rows.OrderBy(r=>r.Name,StringComparer.OrdinalIgnoreCase).ToArray();
    }
}

public sealed record QuickDriveVehicleTemplate(string Kuid, string Name,
    VehiclePhysicsSpec Spec, IReadOnlyList<ConsistPartData> Parts,
    NativeVehicleTrackOffsets Offsets)
{
    internal TrainzLab.Engine.Surveyor.Native.SurveyorNativeKuid? PreparedResource98 { get; init; }
}

/// <summary>Durable identity of a newly placed original template. It is not an
/// authored profile seed: no source profile offset or captured seed is invented.</summary>
public sealed record NativeQuickDrivePlacementOrigin(string ConsistKuid,
    string SourceSha256, NativeTrackCoordinate ClickedFrontPlane, bool Forward,
    int SourceConsistIndex, IReadOnlyList<QuickDriveSavedVehicle> Descriptors,byte ClassMarker=0,
    NativeQuickDriveRouteOrigin? Route=null,NativeRecipePlacementOrigin132? Recipe=null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public NativeUserConsistDefinition89? User {get;init;}
}

/// <summary>Validated, unpublished owners. The normal-session admission seam
/// must append these owners to its EXISTING world; replacing/suspending that
/// world or claiming success before admission is forbidden.</summary>
public sealed record NativeQuickDrivePlacementPlan(Train Train,
    IReadOnlyList<NativeAuthoredVehicleBinding> Bindings,
    IReadOnlyDictionary<TrainVehicle,byte> ControlOrientation,
    NativeQuickDrivePlacementOrigin Origin, bool TurnaroundAfterAdmission);

public static class NativeQuickDrivePlacement
{
    private static bool Finite(NativeVehicleTrackOffsets o)
        =>new[]{o.FrontCoupler,o.RearCoupler,o.Bogie0,o.Bogie1}.All(float.IsFinite)
          &&o.FrontCoupler+o.RearCoupler>0;

    /// <summary>Exact 0x51ff94 and forward branch of0x541af8. Each float
    /// subtraction is a distinct original binary32 traversal, including the
    /// half NEW vehicle's +0x4ec slack. Failure is retained before publication.</summary>
    public static IReadOnlyList<NativeTrackCoordinate> FactoryCoordinates(INativeTrackRoute route,
        NativeTrackCoordinate clickedFrontPlane,IReadOnlyList<NativeVehicleTrackOffsets> spans,
        IReadOnlyList<float> slack)
    {
        if(spans.Count==0||spans.Count!=slack.Count||spans.Any(o=>!Finite(o))||
            slack.Any(v=>!float.IsFinite(v)||v<0)||!route.TryLength(clickedFrontPlane.Edge,out float length)||
            !float.IsFinite(clickedFrontPlane.Distance)||clickedFrontPlane.Distance<0||clickedFrontPlane.Distance>length)
            throw new InvalidDataException("Invalid original consist placement inputs.");
        NativeTrackCoordinate Walk(NativeTrackCoordinate c,float delta)
        {
            var result=NativeTrackTraversal.Advance(route,c,delta);
            if(!result.Completed)throw new InvalidDataException("The consist does not fit the connected track at this position.");
            return result.Coordinate;
        }
        var result=new List<NativeTrackCoordinate>{Walk(clickedFrontPlane,-spans[0].FrontCoupler)};
        for(int i=1;i<spans.Count;i++)
        {
            var rear=Walk(result[i-1],-spans[i-1].RearCoupler);
            var withSlack=Walk(rear,slack[i]*-.5f);
            result.Add(Walk(withSlack,-spans[i].FrontCoupler));
        }
        return result.AsReadOnly();
    }

    private static NativeTrackCoordinate Flip(INativeTrackRoute route,NativeTrackCoordinate coordinate)
    {
        if(!route.TryLength(coordinate.Edge,out float length))throw new InvalidDataException("Placed vehicle lost its source track.");
        return coordinate with { Flipped=!coordinate.Flipped,Distance=coordinate.Distance<length?length-coordinate.Distance:0f };
    }

    public static NativeQuickDrivePlacementPlan Prepare(TrainSim world, SceneAssets assets,
        QuickDriveSavedConsist consist,IReadOnlyDictionary<string,QuickDriveVehicleTemplate> catalog,
        NativeTrackCoordinate clickedFrontPlane,bool forward=true)
        => PrepareCatalog97f11(world, assets, consist, catalog, clickedFrontPlane, forward, null);

    private static NativeQuickDrivePlacementPlan PrepareCatalog97f11(TrainSim world, SceneAssets assets,
        QuickDriveSavedConsist consist, IReadOnlyDictionary<string,QuickDriveVehicleTemplate> catalog,
        NativeTrackCoordinate coordinate, bool forward, NativeRailPoseMap? startupRailPoses)
        => Prepare(world, assets, consist, consist.Vehicles.Select(descriptor =>
        {
            if (!catalog.TryGetValue(descriptor.Kuid, out var model) ||
                model.PreparedResource98.HasValue && !assets.MatchesPreparedVehicle98(descriptor))
                throw new InvalidDataException("The exact consist vehicle model is not installed: " + descriptor.Kuid);
            return model;
        }).ToArray(), coordinate, forward, null, startupRailPoses: startupRailPoses);

    public static NativeQuickDrivePlacementPlan Prepare(TrainSim world,SceneAssets assets,
        NativeQuickDriveRouteDescriptor descriptor,NativeTrackCoordinate clickedFrontPlane,bool forward=true)
    {
        if(world.NativeWorld is null)throw new InvalidOperationException("Route placement requires the current native world.");
        descriptor.Origin.Validate(world.QuickDriveNextSourceConsistIndex);
        if(!ReferenceEquals(descriptor.Target.World,world)||descriptor.Templates.Count!=descriptor.Origin.Vehicles.Count||
            descriptor.Templates.Where((t,i)=>t.Kuid!=descriptor.Origin.Vehicles[i].Kuid).Any())
            throw new InvalidDataException("Captured route model owners differ from their descriptor.");
        var parents=world.Trains.SelectMany(t=>t.Vehicles).Concat(world.NativeWorld!.MovementWorldOrder)
            .Concat(world.QuickDriveOrigins.Keys).Concat(world.QuickDriveRetainedCloneTombstones.SelectMany(c=>c.Members)).Distinct()
            .ToDictionary(c=>c.SourceKey,StringComparer.Ordinal);
        for(int i=0;i<descriptor.Templates.Count;i++)
        {
            var captured=descriptor.Templates[i];var source=descriptor.Origin.Vehicles[i];
            if(!parents.TryGetValue(source.SourceVehicleKey,out var parent)||parent.Spec.Traincar!=source.Kuid||
                !ReferenceEquals(captured.Spec,parent.Spec)||!ReferenceEquals(captured.Parts,parent.SourceParts)||
                captured.Offsets!=NativeProductionVehicleInputs.Spans(parent))
                throw new InvalidDataException("Captured route template is not its canonical original parent model.");
        }
        var consist=new QuickDriveSavedConsist("",descriptor.Origin.Name,
            descriptor.Origin.Vehicles.Select(v=>new QuickDriveSavedVehicle(v.Kuid,v.Facing)).ToArray(),descriptor.Origin.DescriptorSha256);
        return Prepare(world,assets,consist,descriptor.Templates,clickedFrontPlane,forward,descriptor.Origin);
    }

    public static NativeQuickDrivePlacementPlan PrepareUser89(TrainSim world,SceneAssets assets,
        NativeUserConsistDefinition89 definition,IReadOnlyDictionary<string,QuickDriveVehicleTemplate> catalog,
        NativeTrackCoordinate clickedFrontPlane,bool forward=true)
        => PrepareUser89(world, assets, definition, catalog, clickedFrontPlane, forward, null);

    internal static NativeQuickDrivePlacementPlan PrepareUser89(TrainSim world,SceneAssets assets,
        NativeUserConsistDefinition89 definition,IReadOnlyDictionary<string,QuickDriveVehicleTemplate> catalog,
        NativeTrackCoordinate clickedFrontPlane,bool forward,NativeRailPoseMap? startupRailPoses)
    {
        var prepared = RosworthPlacementAssets97f11.TryGet(assets);
        if (prepared is not null && ReferenceEquals(prepared.Models, catalog) &&
            prepared.Identity.Sha256 == definition.ModelCatalogSha256)
            prepared.Identity.Validate(definition);
        else
            definition.ValidateModelCatalog(File.ReadAllBytes(Path.Combine(assets.AssetsDir,"catalog","quickdrive_vehicle_templates.json")));
        definition.ValidatePreparedModels98(assets);
        // Empty asset KUID and explicit User provenance: never impersonate an original consist asset.
        var transport=new QuickDriveSavedConsist("",definition.Name,definition.Vehicles,definition.DefinitionSha256);
        var plan=PrepareCatalog97f11(world,assets,transport,catalog,clickedFrontPlane,forward,startupRailPoses);
        return plan with{Origin=plan.Origin with{User=definition.Capture()}};
    }

    internal static NativeQuickDrivePlacementPlan PrepareRecipe132(TrainSim world,SceneAssets assets,
        NativeRecipePlacementOrigin132 recipe,IReadOnlyDictionary<string,QuickDriveVehicleTemplate> catalog,
        NativeTrackCoordinate factoryReference)
    {
        recipe.ValidateModelCatalog(File.ReadAllBytes(Path.Combine(assets.AssetsDir,"catalog","quickdrive_vehicle_templates.json")));
        if(!catalog.TryGetValue(recipe.ModelKuid,out var model)||model.Kuid!=recipe.ModelKuid||model.Spec.Traincar!=recipe.ModelKuid)
            throw new InvalidDataException("Original recipe model is unavailable or foreign.");
        //430a24's native descriptor constructor uses facing1. The source script
        //applies its descriptor facing AFTER Reposition/permit transfer.
        var descriptor=new QuickDriveSavedConsist("","Portal recipe",new[]{new QuickDriveSavedVehicle(recipe.ModelKuid,true)},recipe.DescriptorSha256);
        return Prepare(world,assets,descriptor,new[]{model},factoryReference,true,null,recipe.Capture());
    }

    private static NativeQuickDrivePlacementPlan Prepare(TrainSim world,SceneAssets assets,
        QuickDriveSavedConsist consist,IReadOnlyList<QuickDriveVehicleTemplate> originalTemplates,
        NativeTrackCoordinate clickedFrontPlane,bool forward,NativeQuickDriveRouteOrigin? routeOrigin,NativeRecipePlacementOrigin132? recipeOrigin=null,
        NativeRailPoseMap? startupRailPoses=null)
    {
        if(world.NativeWorld is null||world.AuthoredGeometry is not {} geometry||world.AuthoredControls is null||
            world.ManagerMembership is null||world.NativeWorldRefusal is not null)
            throw new InvalidOperationException("New train placement requires the live native normal-session owners.");
        byte classMarker=TrainSim.QuickDriveTrackClass(assets,clickedFrontPlane);
        var source=forward?consist.Vehicles.ToArray():consist.Vehicles.Reverse().ToArray();
        var templates=(forward?originalTemplates:originalTemplates.Reverse()).ToArray();
        if(templates.Any(t=>t.Spec.Source=="fallback"||t.Spec.Engine is null||!Finite(t.Offsets)||t.Parts.Count==0))
            throw new InvalidDataException("Original consist model/physics/spans are incomplete.");
        var coords=FactoryCoordinates(geometry.Route.Route,clickedFrontPlane,
            templates.Select(t=>t.Offsets).ToArray(),templates.Select(t=>t.Spec.MaxCouplerGap).ToArray());
        var all=world.NativeWorld.MovementWorldOrder.Concat(world.Trains.SelectMany(t=>t.Vehicles)).Distinct().ToArray();
        int index=Math.Max(world.QuickDriveNextSourceConsistIndex,
            checked(all.Select(v=>v.SourceConsistIndex).DefaultIfEmpty(-1).Max()+1));
        var cars=new List<TrainVehicle>();var bindings=new List<NativeAuthoredVehicleBinding>();
        var orientations=new Dictionary<TrainVehicle,byte>();var physicalReverse=new List<bool>();
        var rail = startupRailPoses is { } shared && shared.IsFor97f11(assets, world.Network, geometry.Route.Route)
            ? shared : new NativeRailPoseMap(assets, world.Network, geometry.Route.Route);
        for(int i=0;i<source.Length;i++)
        {
            var t=templates[i];bool reversed=forward?!source[i].Facing:source[i].Facing;
            var coordinate=reversed?Flip(geometry.Route.Route,coords[i]):coords[i];
            var (frontContact,rearContact)=VehicleContactSpan.Select(t.Parts);
            // Display names need only be unique in this world. Asset KUID and
            // placement origin remain the durable identities, never this label.
            string name=t.Name+" ["+index+":"+i+"]";
            var car=new TrainVehicle{Name=name,SourceConsistIndex=index,SourceVehicleIndex=i,
                AuthoredSeed=null,Length=t.Offsets.FrontCoupler+t.Offsets.RearCoupler,Reversed=false,
                Spec=t.Spec,SourceParts=t.Parts,ContactFrontZ=frontContact?.Offset.Z,ContactRearZ=rearContact?.Offset.Z,
                OriginalCouplerOffsets=new(t.Offsets.FrontCoupler,t.Offsets.RearCoupler)};
            var motion=new NativeMotionVehicle{Id=car.SourceKey,MassKg=t.Spec.MassKg,SlackMeters=t.Spec.MaxCouplerGap,
                HasControls=true,HasPhysics=true,HasManager=true};
            var owner=new NativeSourceVehicleGeometry.Vehicle{Motion=motion,Coordinate=coordinate,Offsets=t.Offsets};
            if(!rail.TryResolve(coordinate,out var pose)||!rail.TryResolveDirected(coordinate,true,out var frontAxis)||
                !world.Network.IsDrivable(pose.Edge))
                throw new InvalidDataException("The source placement has no loaded drivable rail correspondence.");
            car.Pose=pose;
            car.Reversed=frontAxis.Dir==pose.Dir;
            cars.Add(car);bindings.Add(new(car,owner,AuthoredSeedCoordinateKind.Raw));
            orientations.Add(car,reversed?(byte)1:(byte)0);physicalReverse.Add(reversed);
        }
        // Only unpublished motion owners are linked. No existing vehicle,
        // identity pool, manager, scene, VM object or native world is mutated.
        for(int i=0;i<cars.Count;i++)
        {
            var motion=bindings[i].Geometry.Motion;
            var previous=i>0?bindings[i-1].Geometry.Motion:null;
            var next=i+1<cars.Count?bindings[i+1].Geometry.Motion:null;
            motion.Front=physicalReverse[i]?next:previous;
            motion.Rear=physicalReverse[i]?previous:next;
            motion.FrontConnected=motion.Front is not null;
            motion.RearConnected=motion.Rear is not null;
        }
        var proposalGeometry=geometry.Route.CreateGeometry(bindings.Select(b=>b.Geometry).ToArray());
        for(int i=1;i<bindings.Count;i++)
        {
            var a=bindings[i-1].Geometry;var b=bindings[i].Geometry;
            bool aFront=physicalReverse[i-1],bFront=!physicalReverse[i];
            float gap=NativePhysicalConnection.EndpointDistance(
                proposalGeometry.Point(a,aFront?NativeVehiclePoint.FrontCoupler:NativeVehiclePoint.RearCoupler),
                proposalGeometry.Point(b,bFront?NativeVehiclePoint.FrontCoupler:NativeVehiclePoint.RearCoupler));
            // New-peer 0x5444fc/0x51d684 publishes the bounded float distance
            // into both double stores, including when the meshes are reversed.
            if(!(gap>100f)&&!(gap< -100f))
            {
                if(aFront)a.Motion.FrontGapMeters=gap;else a.Motion.RearGapMeters=gap;
                if(bFront)b.Motion.FrontGapMeters=gap;else b.Motion.RearGapMeters=gap;
            }
        }
        float projectionError=0,reconstructionError=0,offset=0;
        for(int i=0;i<cars.Count;i++)
        {
            var sourcePosition=NativeNormalReadback.RenderPosition(geometry.Route.Route.SamplePoint(bindings[i].Geometry.Coordinate).Coordinates);
            projectionError=MathF.Max(projectionError,(sourcePosition-world.Network.PositionAt(cars[i].Pose)).Length);
            if(i>0)offset+=(cars[i-1].Length+cars[i].Length)*.5f;
            var reconstructed=world.Network.Advance(cars[0].Pose,offset);
            reconstructionError=MathF.Max(reconstructionError,(world.Network.PositionAt(reconstructed)-world.Network.PositionAt(cars[i].Pose)).Length);
        }
        var train=new Train(world.Network){Name=consist.Name,ConsistIndex=index,Vehicles=cars,
            BindProjectionError=projectionError,BindReconstructionError=reconstructionError};
        // The original ConsistDataHandler publishes the native per-car stop
        // request after admission. A permanent PC handbrake is a different input.
        train.RecomputePhysics();
        train.Physics.EngineControls.Graph.State.ClassMarker=classMarker;
        if(routeOrigin is not null)
        {
            var productCatalog=new NativeProductCatalog(assets.AssetsDir);
            var descriptors=(forward?routeOrigin.Vehicles:routeOrigin.Vehicles.Reverse()).ToArray();
            for(int i=0;i<cars.Count;i++)NativeQuickDriveProductLoad.Apply(
                productCatalog.Bind(cars[i].Dynamics!,cars[i].Spec),descriptors[i].Loads);
        }
        var origin=new NativeQuickDrivePlacementOrigin(consist.Kuid,consist.SourceSha256,
            clickedFrontPlane,forward,index,Array.AsReadOnly(source),classMarker,routeOrigin,recipeOrigin);
        return new(train,bindings.AsReadOnly(),new ReadOnlyDictionary<TrainVehicle,byte>(orientations),origin,!forward);
    }
}
