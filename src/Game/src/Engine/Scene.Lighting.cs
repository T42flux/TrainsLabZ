using System.Runtime.CompilerServices;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class Scene
{
    /// <summary>The current drawable body frame for the source ATCH position.</summary>
    internal Matrix4 LightingPlacementTransform(int index)
    {
#if TRAINZLAB_SURVEYOR_90S1
        if (_surveyorOccurrences21.TryGetValue(index, out var occurrence))
            return occurrence.Batch.Models[occurrence.Slot];
#endif
        var p = Assets.Placements[index];
        return Matrix4.CreateScale(p.Scale == 0 ? 1 : p.Scale) *
            Matrix4.CreateRotationY(MathHelper.DegreesToRadians(_sceneryYaws[index])) *
            Matrix4.CreateTranslation(p.Position);
    }

    internal bool LightingPlacementVisible98(int index)
    {
#if TRAINZLAB_SURVEYOR_90S1
        if (!_surveyorOccurrences21.TryGetValue(index, out var occurrence)) return false;
        var batch = occurrence.Batch;
        int slot = occurrence.Slot;
        return batch.HiddenSlots89?[slot] != true && batch.SurveyorReplacedSlots21?[slot] != true &&
            batch.SurveyorOriginalHiddenSlots26?[slot] != true &&
            batch.ClassicDetailSlots98?[slot] is not { IsVisible: false };
#else
        return true;
#endif
    }
}

/// <summary>Original light-index masks and per-mesh ATCH emitters. Modern lamps
/// consume their real decided aspect. Mode0 lamps consume retained native
/// policy and enabled454, including the actual fresh policy0. No fitted points
/// or fabricated script decisions supply emitters.</summary>
public sealed partial class SceneLightingSystem
{
    private static readonly ConditionalWeakTable<Scene, SceneLightingSystem> Owners = new();
    private readonly Scene scene;
    private readonly Dictionary<string, LightAsset> signals = new();
    private readonly Dictionary<string, LightAsset> vehicles = new();
    private readonly Dictionary<string, Instance> instances = new();
    private readonly Dictionary<string, OpticalProfile> profiles = new();
    private readonly Dictionary<string, NativeCoronaState> coronas = new();
    private readonly string? whiteCorona;
#if TRAINZLAB_SURVEYOR_90S1
    private readonly Dictionary<string, NativeLegacySignalLightCatalog83.Light[]>? mode0Lights98;
    private readonly Dictionary<string, NativeLegacySignalLightCatalog83.Light[]> localMode0Lights98 = new(StringComparer.Ordinal);
#else
    private readonly NativeLegacySignalLightCatalog83? legacySignals83;
#endif
    public int LegacySignalLightsLastFrame83 {get;private set;}
    public int LegacyPermissionBlockedLastFrame83 {get;private set;}
    public int SignalLightsLastFrame { get; private set; }
    public int HeadlightsLastFrame { get; private set; }
    public int TailLightsLastFrame930 {get;private set;}
    public int UnboundSignalsLastFrame { get; private set; }
    public static SceneLightingSystem For(Scene scene) => Owners.GetValue(scene, s => new(s));
    private sealed record Point(int Index, Vector3 Position, Vector3 Facing, string? Texture,
        float Flash, float Offset, float Duty,bool Ditch,bool Tail=false,float Size=.2f);
    private sealed record LightAsset(Point[] Points, Dictionary<int,int[]> Aspects,Vector3 DitchColor);
    private sealed record Instance(string Kuid, int Placement);
    private sealed record OpticalProfile(float[] Low,float[] High,float FlashScale,
        Vector3 Color,Vector3 DitchColor,bool RequiresFuel,Dictionary<string,Vector3> Limits);

    private SceneLightingSystem(Scene owner)
    {
        scene=owner;
#if TRAINZLAB_SURVEYOR_90S1
        foreach (var (resource, entry) in scene.Assets.LocalAddons98.Trackside)
        {
            if (entry.LocalSignal98 is not { } localSignal) continue;
            string kuid = Surveyor.ManagedS1.SurveyorTrackside97.Wire(resource);
            if (localSignal.LegacyFlares98 is { } flares)
                localMode0Lights98.Add(kuid, DriverMode0SignalLamps98.FromLocal(scene.Assets.AssetsDir, flares));
            else
                signals.Add(kuid, new(
                    localSignal.Lamps.Select(lamp => new Point(lamp.Index, lamp.Position, lamp.Facing,
                        localSignal.TexturePath(lamp), 0, 0, .5f, false)).ToArray(), localSignal.Aspects, Vector3.One));
        }
#endif
        string path=Path.Combine(scene.Assets.AssetsDir,"lighting",NativeRouteContent111.LightingFile(scene.Assets.MapId));
        if(!File.Exists(path))
        {
            JoinEditedSignalLamps98();
            Console.WriteLine("lighting: route lighting catalogue absent");
            return;
        }
        using var doc=JsonDocument.Parse(File.ReadAllText(path));
        if(doc.RootElement.GetProperty("schema").GetString()!="simulator-lighting/1")
            throw new InvalidDataException("Unknown Simulator lighting catalog");
        whiteCorona=Path.Combine(scene.Assets.AssetsDir,doc.RootElement.GetProperty("headlightCorona").GetString()!.Replace('/',Path.DirectorySeparatorChar));
        void Load(JsonElement catalog, string name, Dictionary<string,LightAsset> target, string assetRoot)
        {
            foreach(var row in catalog.GetProperty(name).EnumerateObject())
            {
                var pts=new List<Point>();
                foreach(var p in row.Value.GetProperty("lights").EnumerateArray())
                {
                    var xyz=p.GetProperty("position");
                    string? texture=p.TryGetProperty("texture",out var t)?
                        Path.Combine(assetRoot,t.GetString()!.Replace('/',Path.DirectorySeparatorChar)):null;
                    float Scalar(string k,float fallback)=>p.TryGetProperty(k,out var value)?
                        value.ValueKind==JsonValueKind.Array?value[0].GetSingle():value.GetSingle():fallback;
                    Vector3 position=new(xyz[0].GetSingle(),xyz[1].GetSingle(),xyz[2].GetSingle());
                    float[] rotation=p.GetProperty("orientation").EnumerateArray().Select(v=>v.GetSingle()).ToArray();
                    pts.Add(new(p.GetProperty("index").GetInt32(),position,NativeLighting.AttachmentFacing(position,rotation),
                        texture,Scalar("flash",0),Scalar("flashOffset",0),Scalar("flashDutyCycle",.5f),
                        p.TryGetProperty("kind",out var kind)&&kind.GetString()=="ditch"));
                }
                var aspects=new Dictionary<int,int[]>();
                if(row.Value.TryGetProperty("aspects",out var table))
                    foreach(var state in table.EnumerateObject())
                        aspects[int.Parse(state.Name)]=state.Value.EnumerateArray().Select(i=>i.GetInt32()).ToArray();
                Vector3 ditchColor=new(1,.8f,.8f);
                if(row.Value.TryGetProperty("ditchColor",out var dc))
                    ditchColor=new(dc[0].GetSingle(),dc[1].GetSingle(),dc[2].GetSingle());
                target[row.Name]=new(pts.ToArray(),aspects,ditchColor);
            }
        }
        string? supplementalDefinitions98 = null;
        Load(doc.RootElement,"signals",signals,scene.Assets.AssetsDir);
        Load(doc.RootElement,"vehicles",vehicles,scene.Assets.AssetsDir);
#if TRAINZLAB_SURVEYOR_90S1
        var (catalogue98, _) = InstalledTrackObjects98.CatalogueContext(scene.Assets.AssetsDir);
        string supplemental98 = Path.Combine(catalogue98, InstalledTrackObjects98.SignalDirectoryName, "signal-lighting.json");
        if (File.Exists(supplemental98))
        {
            using var source98 = JsonDocument.Parse(File.ReadAllBytes(supplemental98));
            Load(source98.RootElement,"signals",signals,Path.GetDirectoryName(catalogue98)!);
            supplementalDefinitions98 = Path.Combine(Path.GetDirectoryName(supplemental98)!, "signal-defaults.json");
        }
#endif
        // Vehicle point order is immutable for this Scene. Preserve the stable
        // ordinal used by optical profiles without sorting/copying per car/frame.
        foreach(var key in vehicles.Keys.ToArray())
        {
            var asset=vehicles[key];
            vehicles[key]=asset with { Points=asset.Points.OrderBy(p=>p.Ditch).ThenBy(p=>p.Index).ToArray() };
        }
#if TRAINZLAB_SURVEYOR_90S1
        mode0Lights98 = DriverMode0SignalLamps98.Load(scene.Assets.AssetsDir);
#else
        legacySignals83=NativeLegacySignalLightCatalog83.LoadOptional(scene.Assets);
#endif
        // A new versioned input leaves build70's accepted catalog immutable.
        string profilePath=Path.Combine(scene.Assets.AssetsDir,"lighting",NativeRouteContent111.LightingProfilesFile(scene.Assets.MapId));
        using(var profileDoc=JsonDocument.Parse(File.ReadAllText(profilePath)))
        {
            var root=profileDoc.RootElement;
            string hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
            if(root.GetProperty("schema").GetString()!="simulator-lighting-profiles/2"||
                root.GetProperty("catalogSha256").GetString()!=hash)
                throw new InvalidDataException("Lighting optical profiles do not match the installed source catalog.");
            foreach(var row in root.GetProperty("vehicles").EnumerateObject())
            {
                var p=row.Value;
                float[] Values(string k)=>p.GetProperty(k).EnumerateArray().Select(x=>x.GetSingle()).ToArray();
                Vector3 Color(string k){var a=Values(k);return new(a[0],a[1],a[2]);}
                var limits=new Dictionary<string,Vector3>();
                foreach(var limit in p.GetProperty("limits").EnumerateObject())
                    limits[limit.Name]=new(limit.Value[0].GetSingle(),limit.Value[1].GetSingle(),limit.Value[2].GetSingle());
                profiles[row.Name]=new(Values("lowBeam"),Values("highBeam"),p.GetProperty("flashScale").GetSingle(),
                    Color("lightColor"),Color("ditchColor"),p.GetProperty("requiresFuel").GetBoolean(),limits);
            }
        }
        var edited = scene.Assets.NativeRemainingPlan93?.Scenery;
        if(edited is null && doc.RootElement.GetProperty("instances").TryGetProperty(scene.Assets.MapId,out var joins))
            foreach(var row in joins.EnumerateObject())
            {
                var indices=row.Value.GetProperty("placementIndices");
                int index=indices[0].GetInt32();
                if(index<0||index>=scene.Assets.Placements.Count)
                    throw new InvalidDataException("Lighting placement outside scene: "+row.Name);
                instances[row.Name]=new(row.Value.GetProperty("kuid").GetString()!,index);
            }
        if(edited is null) LoadClassicMounts98(doc.RootElement.GetProperty("signals"), supplementalDefinitions98);
        JoinEditedSignalLamps98();
        Console.WriteLine($"lighting: {signals.Count} source signal assets, {vehicles.Count} traincars, {instances.Count} authored record joins");
    }

    private void JoinEditedSignalLamps98()
    {
        if (scene.Assets.NativeRemainingPlan93?.Scenery is { } edited)
        {
            foreach(var (alias,key) in edited.ActorAliases)
            {
                const string prefix="route:";
                if(!alias.StartsWith(prefix,StringComparison.Ordinal) ||
                    !edited.Actors.TryGetValue(key,out var signal) || signal.DormantTrackside98 ||
                    signal.Actor.Tag != 0x73674f62 || signal.PlacementIndices.Count==0)continue;
                var resource = signal.Actor.Resource;
#if TRAINZLAB_SURVEYOR_90S1
                string kuid = LocalTrackSignal98.ScriptKuid(scene.Assets, resource);
#else
                string kuid = NativeDomainBytes93.Kuid(resource);
#endif
#if TRAINZLAB_SURVEYOR_90S1
                if (!signals.ContainsKey(kuid) && !localMode0Lights98.ContainsKey(kuid)) continue;
#else
                if(!signals.ContainsKey(kuid))continue;
#endif
                var instance=new Instance(kuid,signal.PlacementIndices[0]);
                instances[alias]=instance;
                instances[alias["route:".Length..]]=instance;
            }
        }
    }

#if TRAINZLAB_SURVEYOR_90S1
    private int LocalMode0Placement98(GslSignalInfo signal)
    {
        int placement = -1;
        foreach (string alias in signal.RecordIds)
        {
            if (!instances.TryGetValue(alias, out var instance) || instance.Kuid != signal.Kuid ||
                (placement >= 0 && placement != instance.Placement)) return -1;
            placement = instance.Placement;
        }
        return placement;
    }
#endif

    public void Build(TrainSim? sim,IReadOnlyList<GslSignalInfo> infos,
        IReadOnlyList<GslSignalState> states,double time,List<SignalLampDraw> output,float environmentFactor=0)
    {
        output.Clear(); SignalLightsLastFrame=0; HeadlightsLastFrame=0;TailLightsLastFrame930=0; UnboundSignalsLastFrame=0;
        LegacySignalLightsLastFrame83=0; LegacyPermissionBlockedLastFrame83=0;
        foreach(var info in infos)
        {
            if(info.Index<0||info.Index>=states.Count)continue;
            var state=states[info.Index];
            if (scene.Assets.HighlandSearchlights98 is { } searchlights && info.Kuid is "-12:214" or "-12:24004")
            {
                HighlandSearchlight98? light = null;
                foreach (string id in info.RecordIds)
                    if (searchlights.TryGetValue(id, out light)) break;
                if (light is null || light.Kuid != info.Kuid) { UnboundSignalsLastFrame++; continue; }
                if (!state.Decided || !state.Lit || !scene.LightingPlacementVisible98(light.Placement) ||
                    !light.Aspects.TryGetValue(state.State, out var aspect) || !FlashVisible(time, aspect.Frequency, aspect.Offset, aspect.Duty)) continue;
                Matrix4 pose = scene.LightingPlacementTransform(light.Placement);
                string key = light.CoronaKey;
                if (!coronas.TryGetValue(key, out var corona)) coronas[key] = corona = NativeLighting.SignalCorona();
                output.Add(new(Vector3.TransformPosition(aspect.Position, pose), Vector3.One, .15f,
                    Vector3.Normalize(Vector3.TransformNormal(aspect.Facing, pose)), aspect.Texture, Corona: corona));
                SignalLightsLastFrame++;
                continue;
            }
#if TRAINZLAB_SURVEYOR_90S1
            bool localMode0 = localMode0Lights98.TryGetValue(info.Kuid, out var legacyLights);
            if (localMode0 || (mode0Lights98 is not null && mode0Lights98.TryGetValue(info.Kuid, out legacyLights)))
            {
                if (legacyLights!.Length == 0) continue;
                int placement = localMode0 ? LocalMode0Placement98(info) : DriverMode0SignalLamps98.FindPlacement(
                    scene.Assets.MapId, scene.Assets.NativeRemainingPlan93?.Scenery, info);
                if (!localMode0 && placement < 0 && scene.Assets.NativeRemainingPlan93?.Scenery is null)
                    foreach(string alias in info.RecordIds)
                        if(instances.TryGetValue(alias,out var mount) && mount.Kuid == info.Kuid)
                        { placement=mount.Placement; break; }
#else
            if(legacySignals83 is not null&&legacySignals83.TryFind(info.RecordIds,out var legacy))
            {
                int placement = legacy.Kuid == info.Kuid ? legacy.Placement : -1;
                var legacyLights = legacy.Lights;
#endif
                if((uint)placement >= (uint)scene.Assets.Placements.Count ||
                    sim?.LegacySignalLighting83 is not {} native ||
                    !native.TryRead(info.RecordIds,state.NativeLampEnabled83,out var retained))
                {UnboundSignalsLastFrame++;continue;}
                //1a8ed0 gates native updates, not367de4 rendering. An active
                //restricted controller leaves the actual retained policy/lamp.
                if(!retained.PermissionReady)LegacyPermissionBlockedLastFrame83++;
                if(!retained.Enabled || !scene.LightingPlacementVisible98(placement))continue;
                Matrix4 legacyModel=scene.LightingPlacementTransform(placement);
                foreach(var point in legacyLights)
                {
                    if(point.Policy!=retained.Policy)continue;
                    Vector3 position=Vector3.TransformPosition(point.Position,legacyModel);
                    Vector3 facing=Vector3.Normalize(Vector3.TransformNormal(point.Facing,legacyModel));
                    string key="legacy-signal:"+placement+":"+point.Name;
                    if(!coronas.TryGetValue(key,out var corona))
                        coronas[key]=corona=NativeLighting.SignalCorona();
                    output.Add(new(position,Vector3.One,.15f,facing,point.Texture,Corona:corona));
                    SignalLightsLastFrame++;LegacySignalLightsLastFrame83++;
                }
                continue;
            }
            if(!state.Decided||!state.Lit)continue;
            Instance? instance=null;
            foreach(string record in info.RecordIds)
                if(instances.TryGetValue(record,out instance))break;
            if(instance is null || instance.Kuid!=info.Kuid || !signals.TryGetValue(info.Kuid,out var asset))
            { UnboundSignalsLastFrame++; continue; }
            if(!scene.LightingPlacementVisible98(instance.Placement) ||
                !asset.Aspects.TryGetValue(state.State,out int[]? mask))continue;
            Matrix4 model=scene.LightingPlacementTransform(instance.Placement);
            foreach(int index in mask)
            {
                Point? p = null;
                foreach(Point candidate in asset.Points)
                {
                    if(candidate.Index != index) continue;
                    p = candidate;
                    break;
                }
                if(p is null||!FlashVisible(time,p.Flash,p.Offset,p.Duty))continue;
                Vector3 position=Vector3.TransformPosition(p.Position,model);
                Vector3 facing=Vector3.Normalize(Vector3.TransformNormal(p.Facing,model));
                string key="signal:"+instance.Placement+":"+index;
                if(!coronas.TryGetValue(key,out var corona))
                    coronas[key]=corona=NativeLighting.SignalCorona();
                //0x36959c: .15m source radius,3x growth,30m scale,
                // .1..600m squared-distance fade; texture carries bulb color.
                output.Add(new(position,Vector3.One,.15f,facing,p.Texture,Corona:corona));
                SignalLightsLastFrame++;
            }
        }
        HeadlightsLastFrame += scene.BuildClass47HighIntensityLights98(sim, whiteCorona, output);
        var electric98 = scene.BuildPreparedElectricLamps98(sim, whiteCorona, environmentFactor, output);
        HeadlightsLastFrame += electric98.White;
        TailLightsLastFrame930 += electric98.Red;
        if(sim is null)return;
        foreach(Train train in sim.Trains)
        {
            if(train.Consumed||train.Vehicles.Count==0)continue;
            foreach(TrainVehicle car in train.Vehicles)
            {
            if(!car.HeadlightPower)continue;
            if(!vehicles.TryGetValue(car.Spec.Traincar,out var asset)||
                !profiles.TryGetValue(car.Spec.Traincar,out var profile))
            {
                if(!TryDerivedVehicle929(car.Spec.Traincar,out asset,out profile))continue;
            }
            byte orientation;
            bool frontReference,rearReference;
            double fuel;
            if(sim.PhysicalMembership is {} physical&&car.SourceGeometry is {} geometry)
            {
                orientation=physical.ControlOrientation(car);
                frontReference=geometry.Motion.Front is not null;
                rearReference=geometry.Motion.Rear is not null;
                fuel=sim.EngineControls(car).Fuel;
            }
            else
            {
                // Legacy/isolated scenes have no native owners. Their roster
                // remains an explicit compatibility projection, never a claim
                // about the normal native-session input producer.
                int index=train.Vehicles.IndexOf(car);
                orientation=(byte)(car.Reversed?1:0);
                frontReference=orientation==0?index>0:index+1<train.Vehicles.Count;
                rearReference=orientation==0?index+1<train.Vehicles.Count:index>0;
                fuel=car.Spec.Engine?.FuelMassKg??0;
            }
            int end=NativeLighting.ActiveEnd(car.HeadlightPower,profile.RequiresFuel,fuel,orientation,frontReference,rearReference);
            int tailEnd=VehicleTailLampPolicy930.ActiveEnd(car.HeadlightPower,orientation,frontReference,rearReference);
            if(end==0&&tailEnd==0)continue;
            if(car.SourceConsistIndex<0||car.SourceConsistIndex>=scene.Consists.Count)continue;
            ConsistInstance consist=scene.Consists[car.SourceConsistIndex];
            int vi=car.SourceVehicleIndex;
            if(consist.Hidden||vi<0||vi>=consist.VehiclePartStarts.Length)continue;
            int start = Math.Max(0, consist.VehiclePartStarts[vi]);
            int count = Math.Min(consist.VehiclePartCounts[vi], consist.Parts.Count - start);
            ConsistDraw? body = null;
            for(int part = 0; part < count; part++)
            {
                ConsistDraw candidate = consist.Parts[start + part];
                if(candidate.IsBogey || candidate.Hidden) continue;
                body = candidate;
                break;
            }
            if(body is null)continue;
            Matrix4 model=body.Model;
            Vector3 beamFacing=Vector3.Normalize(Vector3.TransformNormal(end==1?Vector3.UnitZ:-Vector3.UnitZ,model));
            Vector3? beamOrigin=profile.Limits.TryGetValue(end==1?"a.limfront":"a.limback",out var limit)
                ?Vector3.TransformPosition(limit,model):null;
            var points=asset.Points;
            for(int ordinal=0;ordinal<points.Length;ordinal++)
            {
                Point point=points[ordinal];
                Vector3 direction=Vector3.Normalize(point.Position);
                int tag=direction.Z>.2f?1:direction.Z<-.2f?2:0;
                if(tag!=(point.Tail?tailEnd:end))continue;
                Vector3 facing=Vector3.Normalize(Vector3.TransformNormal(point.Facing,model));
                Vector3 position=Vector3.TransformPosition(point.Position,model);
                float alpha=point.Tail?1f:NativeLighting.TargetAlpha(environmentFactor,car.Highbeam,point.Ditch,car.DitchFlashing,
                    ordinal,(float)time,profile.FlashScale,profile.Low[ordinal],profile.High[ordinal]);
                string key=car.SourceKey+":"+(point.Tail?"a.tail":point.Ditch?"a.ditch":"a.light")+point.Index;
                if(!coronas.TryGetValue(key,out var corona))
                    coronas[key]=corona=new(){Growth=point.Ditch?2:3,DistanceScale=point.Ditch?100:60,
                        MaximumDistance=point.Ditch?200:1000};
                output.Add(new(position,point.Tail?Vector3.UnitX:point.Ditch?profile.DitchColor:profile.Color,alpha*point.Size,facing,whiteCorona,
                    true,alpha,SurfaceLight:!point.Ditch&&!point.Tail,Corona:corona,SurfaceId:car.SourceKey,
                    SurfacePosition:beamOrigin,SurfaceFacing:beamFacing,
                    SurfacePower:!point.Tail&&environmentFactor>.1f&&beamOrigin is not null?(car.Highbeam?1f:.25f):0,
                    SurfaceRangeScale:car.Highbeam?1f:.25f,SurfaceConeScale:car.Highbeam?1f:.5f));
                if(point.Tail)TailLightsLastFrame930++;else HeadlightsLastFrame++;
            }
            }
        }
    }

    // fix8 (user report 7 Nov 2026: "the class 47 doesn't have ... lights"): traincars imported from PC content keep
    // their lamps as mesh-table corona effects on a.headlight* attachments (switched by their own scripts, which the
    // player does not run), so the mobile light catalogue lists no emitters for them. Such cars now get headlight
    // points from those source attachments, driven by the same native light model as every other traincar: the
    // leading end's lamps only, white, the catalogue's default optical profile (low/high beam divisors 2/1, flash 1,
    // fuel required) and the beam origin at a.limfront/a.limback. Cars listed in the catalogue are unchanged.
    private readonly Dictionary<string,(LightAsset Asset,OpticalProfile Profile)?> derived929=new(StringComparer.Ordinal);
    private JsonDocument? renderAttachments929;
    private bool TryDerivedVehicle929(string kuid,out LightAsset asset,out OpticalProfile profile)
    {
        asset=null!;profile=null!;
        if(string.IsNullOrEmpty(kuid))return false;
        if(!derived929.TryGetValue(kuid,out var entry))
        {
            try{entry=DeriveVehicle929(kuid);}
            catch(Exception e) when(e is IOException or JsonException or InvalidOperationException or KeyNotFoundException or InvalidDataException)
            {Console.WriteLine("lighting: derived lamps for "+kuid+" unavailable: "+e.Message);entry=null;}
            derived929[kuid]=entry;
        }
        if(entry is not {} found)return false;
        asset=found.Asset;profile=found.Profile;return true;
    }
    private (LightAsset Asset,OpticalProfile Profile)? DeriveVehicle929(string kuid)
    {
        string path=Path.Combine(scene.Assets.AssetsDir,"catalog","vehicle_render_attachments.json");
        if(!File.Exists(path))return null;
        renderAttachments929??=JsonDocument.Parse(File.ReadAllBytes(path));
        static Vector3 Render(JsonElement xyz)=>new(xyz[0].GetSingle(),xyz[2].GetSingle(),-xyz[1].GetSingle());
        foreach(var vehicle in renderAttachments929.RootElement.GetProperty("vehicles").EnumerateArray())
        {
            if(vehicle.GetProperty("kuid").GetString()!=kuid)continue;
            if(!vehicle.TryGetProperty("attachments",out var attachments)||!vehicle.TryGetProperty("meshTable",out var table))return null;
            var points=new List<Point>();var seen=new HashSet<string>(StringComparer.Ordinal);
            float[] identity=[1,0,0,0,1,0,0,0,1];
            foreach(var mesh in table.EnumerateObject())
            {
                if(!mesh.Value.TryGetProperty("effects",out var effects))continue;
                foreach(var effect in effects.EnumerateObject())
                {
                    var e=effect.Value;
                    if(!e.TryGetProperty("kind",out var kind)||kind.GetString()!="corona"||!e.TryGetProperty("att",out var att))continue;
                    string name=att.GetString()??"";
                    if(Class47HighIntensityLights98.Supports(kuid) && Class47HighIntensityLights98.IsEffect(name))continue;
                    bool tail=name.StartsWith("a.tailight",StringComparison.Ordinal)||name.StartsWith("a.taillight",StringComparison.Ordinal);
                    if((!tail&&!name.StartsWith("a.headlight",StringComparison.Ordinal))||!seen.Add(name))continue;
                    if(!attachments.TryGetProperty(name,out var frames)||frames.GetArrayLength()==0)continue;
                    Vector3 position=Render(frames[0].GetProperty("frame").GetProperty("positionTrainz"));
                    if(!float.IsFinite(position.X)||!float.IsFinite(position.Y)||!float.IsFinite(position.Z)||position.LengthSquared<.01f)continue;
                    // Mobile traincar lamp attachments are unrotated, facing out of the car; use the same rule.
                    points.Add(new(points.Count,position,NativeLighting.AttachmentFacing(position,identity),null,0,0,.5f,false,tail,
                        tail&&e.TryGetProperty("object-size",out var size)&&float.TryParse(size.ToString(),System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture,out var radius)?radius:.2f));
                }
            }
            if(points.Count==0)return null;
            var limits=new Dictionary<string,Vector3>();
            foreach(string limit in new[]{"a.limfront","a.limback"})
                if(attachments.TryGetProperty(limit,out var frames)&&frames.GetArrayLength()>0)
                    limits[limit]=Render(frames[0].GetProperty("frame").GetProperty("positionTrainz"));
            float[] low=Enumerable.Repeat(2f,Math.Max(20,points.Count)).ToArray(),high=Enumerable.Repeat(1f,Math.Max(20,points.Count)).ToArray();
            var ditch=new Vector3(1,.8f,.8f);
            Console.WriteLine($"lighting: {kuid} lamps derived from {points.Count} source a.headlight corona attachments");
            return (new LightAsset(points.ToArray(),new Dictionary<int,int[]>(),ditch),
                new OpticalProfile(low,high,1f,Vector3.One,ditch,true,limits));
        }
        return null;
    }

    internal static bool FlashVisible(double time,float frequency,float offset,float duty)
    {
        if(frequency<=0)return true;
        double phase=(time*frequency+offset)%1;
        if(phase<0)phase+=1;
        return phase<Math.Clamp(duty,0,1);
    }
}
