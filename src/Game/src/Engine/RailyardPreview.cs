using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed record RailyardPart(Mesh Mesh,SceneMaterial Material,Matrix4 Model,RailyardMaterialTerms Lighting);

/// <summary>GPU ownership for a showroom. No Scene, track network, VM or train
/// simulation is created. All body and bogie attachment frames are retained.</summary>
public sealed class RailyardPreview : IDisposable
{
    private readonly Dictionary<int,Mesh> _meshes=new();
    private readonly Dictionary<int,SceneMaterial> _materials=new();
    private readonly Dictionary<string,Texture> _textures=new(StringComparer.Ordinal);
    private readonly Dictionary<int,RailyardMaterialTerms> _lighting;
    private readonly Dictionary<int,WorldMaterialFinish97f12> _finishes98;
    private readonly StockBumpMaterials98? _stockBump98;
    internal Shader Shader { get; }
    public RailyardCatalog Catalog { get; }
    public List<RailyardPart> Shed { get; }=new();
    public List<RailyardPart> Vehicle { get; }=new();
    private readonly List<RailyardPart> _nextVehicle98=new();
    internal float? ContactShadowFloor98 { get; }
    public RailyardEntry? Selected { get; private set; }
    public NativeVehicleAnimationModel? Animation { get; private set; }
    private double _animationClock, _animationRemainder;
    public NativeRailyardVehicleControls78.Definition? Controls {get;private set;}
    public bool HeadlightPower {get;private set;}
    public int PantographState {get;private set;}
    public bool HasPantographControl98 =>
        Animation?.MeshSlots.ContainsKey(NativeVehicleAnimationModel.PantographSlot98 + "0") == true;
    public float HornRemaining {get;private set;}
    public int HornRequests {get;private set;}
    public int HornReleases {get;private set;}
    public int LightChanges {get;private set;}
    public AudioEngine? Audio {get;private set;}
    public List<SignalLampDraw> Headlights {get;}=new();
    private readonly Dictionary<int,NativeCoronaState> _headlightCoronas=new();
    private const string HornVoice="horn:railyard";
    public float SoundVolume {get;set;}=1;
    public bool SpatialSound {get;set;}=true;
    private const double AnimationTick=1.0/60.0;
    public Camera Camera { get; }=new(new Vector3(20,6,-16),0,0)
        {Near=.1f,Far=250,FovDegrees=NativeRailyardProjection.VerticalFovDegrees};
    // Original MenuCollect ctor37d07c: yaw fraction.7, zoom13. The external
    // consumer is now traced; controls operate on those original scalar fields.
    public NativeRailyardMotion Motion { get; }=new();
    public float Orbit { get; private set; }
    public float Distance=>Motion.Zoom;
    public int SelectionChanges { get; private set; }
    public RailyardPreview(RailyardCatalog catalog)
    {
        Catalog=catalog;
        _lighting=NativeRailyardLighting.Load(Path.Combine(catalog.Visuals.CatalogDir,"railyard-materials74.json"),catalog.Visuals.Meshes);
        foreach (var vehicle in catalog.PreparedVehicles98)
            foreach (var (mesh, terms) in vehicle.Lighting)
                _lighting.Add(mesh, terms);
        _finishes98 = WorldMaterialFinish97f12.Load(catalog.AssetsDir, catalog.Visuals.Meshes,
            catalog.Visuals.Materials);
        _stockBump98 = StockBumpMaterials98.Load(catalog.AssetsDir, catalog.Visuals.Meshes, catalog.PreparedVehicles98);
        Shader=RailyardShader.Create();
        try
        {
            Ensure(catalog.ShedMeshIds);
            ContactShadowFloor98 = FindContactShadowFloor98(catalog);
            foreach(int id in catalog.ShedMeshIds)Shed.Add(Part(id,Matrix4.Identity));
            UpdateCamera();
        }
        catch { Dispose();throw; }
    }
    private static float? FindContactShadowFloor98(RailyardCatalog catalog)
    {
        // Find the rendered receiver directly below the display car's origin.
        // Showroom shed meshes are placed in catalogue coordinates.
        float floor = float.NegativeInfinity;
        foreach (int meshId in catalog.ShedMeshIds)
        {
            var mesh = catalog.Visuals.Meshes[meshId];
            var data = mesh.Vertices;
            for (int i = 0; i + 2 < mesh.Indices.Length; i += 3)
            {
                Vector3 a = Point(mesh.Indices[i]), b = Point(mesh.Indices[i+1]), c = Point(mesh.Indices[i+2]);
                var ab = b - a;
                var ac = c - a;
                float area = ab.X * ac.Z - ab.Z * ac.X;
                if (MathF.Abs(area) < 1e-8f) continue;
                float u = (-a.X * ac.Z + a.Z * ac.X) / area;
                float v = (-ab.X * a.Z + ab.Z * a.X) / area;
                if (u < 0f || v < 0f || u+v > 1f) continue;
                float y = a.Y + u * ab.Y + v * ac.Y;
                if (y <= .025f) floor = MathF.Max(floor, y);
            }
            Vector3 Point(uint index)
            {
                int start = checked((int)index * 8);
                return new(data[start], data[start+1], data[start+2]);
            }
        }
        return float.IsFinite(floor) ? floor : null;
    }
    private void Ensure(IEnumerable<int> meshIds)
    {
        int[] ids=meshIds.Distinct().ToArray();
        int[] materials=ids.Select(i=>Catalog.Visuals.Meshes[i].MaterialId).Distinct().Where(i=>!_materials.ContainsKey(i)).ToArray();
        var images=AssetLoader.LoadVisualTextures(Catalog.Visuals,materials);
        foreach(int id in materials)
        {
            var md=Catalog.Visuals.Materials[id];Texture? texture=null;
            if(md.Texture is {} path)
            {
                if(!_textures.TryGetValue(path,out texture))
                {
                    if(!images.TryGetValue(path,out var image))throw new InvalidDataException("Railyard texture absent: "+path);
                    texture=new Texture(image);_textures.Add(path,texture);
                }
            }
            bool alpha=!md.Name.EndsWith("m.gloss",StringComparison.OrdinalIgnoreCase)&&!md.Name.EndsWith("m.reflect",StringComparison.OrdinalIgnoreCase);
            _finishes98.TryGetValue(id, out var finish);
            Texture? finishTexture = null;
            if (finish?.Map is { } map && !_textures.TryGetValue(map.Path, out finishTexture))
            {
                finishTexture = new Texture(map);
                _textures.Add(map.Path, finishTexture);
            }
            _materials.Add(id,new(){Id=id,Name=md.Name,Texture=texture,BaseColor=md.BaseColor,
                Finish97f12=finish,FinishTexture97f12=finishTexture,
                StockBump98=_stockBump98?.Resolve(id, ResolveBumpTexture98),
                DoubleSided=md.DoubleSided,TextureAlphaIsOpacity=alpha,
                AlphaCut=alpha&&texture is {HasAlpha:true}&&md.BaseColor.W>=1,Blend=md.BaseColor.W<1});
        }
        foreach(int id in ids)
            if(!_meshes.ContainsKey(id))
            {
                var md=Catalog.Visuals.Meshes[id];
                _meshes.Add(id,_stockBump98?.CreateMesh(id,md) ??
                    Mesh.Create(md.Vertices,md.Indices,8,PrimitiveType.Triangles));
            }
    }
    private Texture ResolveBumpTexture98(TextureImage image)
    {
        if (_textures.TryGetValue(image.Path, out var existing)) return existing;
        var texture = new Texture(image, deferGpuUpload: true);
        _textures.Add(image.Path, texture);
        return texture;
    }

    private readonly Dictionary<int, SceneMaterial> _numberMaterials98 = [];
    private RailyardPart Part(int id, Matrix4 model, PreparedVehicleNumbers98? numbers = null)
    {
        var material = _materials[Catalog.Visuals.Meshes[id].MaterialId];
        if (numbers is not null && numbers.Surfaces.TryGetValue(id, out var surface))
        {
            if (!_numberMaterials98.TryGetValue(id, out var numbered))
            {
                var image = numbers.TextureFor(surface, "");
                if (!_textures.TryGetValue(image.Path, out var texture))
                    _textures.Add(image.Path, texture = new Texture(image));
                _numberMaterials98.Add(id, numbered = material.WithNumberTexture98(texture));
            }
            material = numbered;
        }
        var terms = _lighting.TryGetValue(id, out var authored) ? authored :
            throw new InvalidDataException("Original Railyard material missing for mesh " + id);
        return new(_meshes[id], material, model, terms);
    }
    public void Select(RailyardEntry entry)
    {
        if(!Catalog.Entries.Contains(entry))throw new ArgumentException("Vehicle is outside the Railyard catalogue.");
        Ensure(entry.Template.Parts.Select(p=>p.MeshId));
        NativeVehicleAnimationModel? animation=null;
        if(Catalog.Animations is {} catalogue && catalogue.Find(entry.Kuid) is {} definition)
        {
            catalogue.BindOriginalParts(definition,entry.Template.Parts);
            catalogue.ValidateParts(definition,entry.Template.Parts,Catalog.Visuals.Meshes);
            animation=new(catalogue,definition);
            if (definition.InstanceCargo.Count != 0)
            {
                var source = Catalog.PreparedVehicles98.Single(vehicle => vehicle.Template.Kuid == entry.Kuid);
                animation.BindProducts(NativeProductInventory.Restore(source.PreparedProducts98!));
            }
            // The preview owns real GL resources independently of a Scene.
            // CPU decode, selection or a saved flag cannot admit animation.
            bool ready=entry.Template.Parts.All(p=>
                _meshes[p.MeshId].IsGpuResident &&
                (Catalog.Visuals.Materials[Catalog.Visuals.Meshes[p.MeshId].MaterialId].Texture is null ||
                 _materials[Catalog.Visuals.Meshes[p.MeshId].MaterialId].Texture is {IsGpuResident:true}));
            if(!ready)throw new InvalidOperationException("Railyard animation requires every original mesh and authored texture on the GPU.");
            animation.AdmitResources();
        }
        try { BuildVehicleParts98(entry,animation,_nextVehicle98); }
        catch
        {
            animation?.ReleaseResources("Railyard selection could not be admitted.");
            _nextVehicle98.Clear();
            throw;
        }
        StopHorn(true);
        Animation?.ReleaseResources("Railyard selection retired.");
        Animation=animation;_animationClock=_animationRemainder=0;
        Controls=Catalog.VehicleControls.For(entry.Kuid);HeadlightPower=false;PantographState=0;
        _headlightCoronas.Clear();Headlights.Clear();
        Selected=entry;
        Vehicle.Clear();Vehicle.AddRange(_nextVehicle98);_nextVehicle98.Clear();
        SelectionChanges++;UpdateCamera();
    }
    /// <summary>Original3eba34 calls53f088 and resets the context's one-second
    /// countdown. Original3ebe48 calls5297e8 when it crosses zero. The real
    /// audio host owns original start/loop/end resources and release policy.</summary>
    public void SoundHorn()
    {
        if(Controls?.Horn is not {} id)return;
        Audio??=new AudioEngine(Catalog.AssetsDir);
        Audio.BindPreparedVehicleAudio98(Catalog.PreparedVehicles98);
        Audio.SetMasterVolume(SoundVolume);Audio.SetSpatialSound(SpatialSound);
        if (Audio.ResolveHornForTraincar(Controls.Kuid) != id)
        {
            DebugLog.Add(DebugSeverity.Error, "Railyard horn",
                $"{Selected?.Name ?? Controls.Kuid}: horn {id} could not be resolved from the traincar resource.");
            return;
        }
        Audio.SetListener(Camera.Position,Camera.Forward,Vector3.UnitY);
        Audio.StartHorn(id,Vector3.Zero,1,HornVoice,Selected!.Name);
        HornRemaining=1;HornRequests++;
    }
    public void StopHorn(bool immediate=false)
    {
        if(Audio is not null&&(HornRemaining>0||Audio.HornPlaybackActive(HornVoice)))
        {Audio.ReleaseHorn(HornVoice,immediate);HornReleases++;}
        HornRemaining=0;
    }
    public void ToggleLights()
    {
        if(Controls?.HasLights!=true)return;
        HeadlightPower=!HeadlightPower;LightChanges++;RefreshHeadlights();
    }
    public void CyclePantograph()
    {
        if (!HasPantographControl98 || Animation is not { } animation) return;
        // Original menu receiver 0x3ebb20 applies the next mask to the preview car.
        int next = NativeRailyardVehicleControls78.NextPantographState(PantographState);
        animation.SetPantograph98(0, (next & 1) != 0);
        animation.SetPantograph98(1, (next & 2) != 0);
        PantographState = next;
    }
    private void RefreshHeadlights()
    {
        Headlights.Clear();if(Controls is not {} car)return;
        int end=NativeLighting.ActiveEnd(HeadlightPower,car.RequiresFuel,car.Fuel,0,false,false);
        float environment=NativeLighting.EnvironmentNightFactorFromPhase(NativeRailyardLighting.Phase);
        for(int ordinal=0;ordinal<car.Emitters.Count;ordinal++)
        {
            var point=car.Emitters[ordinal];
            Vector3 direction=Vector3.Normalize(point.Position);
            int tag=direction.Z>.2f?1:direction.Z<-.2f?2:0;
            bool powered=end!=0&&tag==end;
            float alpha=powered?NativeLighting.TargetAlpha(environment,false,point.Ditch,false,
                ordinal,(float)_animationClock,car.FlashScale,car.LowBeam[ordinal],car.HighBeam[ordinal]):0;
            if(!_headlightCoronas.TryGetValue(ordinal,out var corona))
                _headlightCoronas[ordinal]=corona=new(){Growth=point.Ditch?2:3,DistanceScale=point.Ditch?100:60,
                    MaximumDistance=point.Ditch?200:1000};
            // Retain a dark target for the actual native per-render fade-out.
            Headlights.Add(new(point.Position,point.Ditch?car.DitchColor:car.LightColor,alpha*.2f,
                point.Facing,Catalog.VehicleControls.CoronaPath,true,alpha,SurfaceLight:false,Corona:corona));
        }
    }
    private void PublishVehicle()
    {
        if(Selected is not {} entry)return;
        BuildVehicleParts98(entry,Animation,Vehicle);
    }
    private void BuildVehicleParts98(RailyardEntry entry,NativeVehicleAnimationModel? animation,List<RailyardPart> parts)
    {
        parts.Clear();
        var numbers = Catalog.PreparedVehicles98.FirstOrDefault(vehicle => vehicle.Template.Kuid == entry.Kuid)?.AlphaNumbers98;
        for(int i=0;i<entry.Template.Parts.Count;i++)
        {
            var p=entry.Template.Parts[i];
            Matrix4 parent=p.PreviewMount98 ??
                (Matrix4.CreateRotationY(MathHelper.DegreesToRadians(p.YawDeg))*Matrix4.CreateTranslation(p.Offset));
            if(animation?.PartInstancePoses(i) is {} instances)
                foreach(var pose in instances)parts.Add(Part(p.MeshId,pose*parent,numbers));
            else parts.Add(Part(p.MeshId,(animation?.PartPose(i)??p.BoneMatrix)*parent,numbers));
        }
    }
    /// <summary>The showroom has no train simulation. Its explicit desktop task
    /// adapter commits the same 60 Hz animation phases used by normal driving;
    /// render/capture polling never advances a clock. Bogies get no drive input.</summary>
    public void Advance(double seconds)
    {
        if(!double.IsFinite(seconds)||seconds<0)throw new ArgumentOutOfRangeException(nameof(seconds));
        _animationRemainder+=seconds;bool changed=false;
        while(_animationRemainder>=AnimationTick)
        {
            _animationRemainder-=AnimationTick;_animationClock+=AnimationTick;
            Motion.Advance((float)AnimationTick);
            AdvanceHornClock98((float)AnimationTick);
            Animation?.Advance(_animationClock,(float)AnimationTick);changed=true;
        }
        if(changed){PublishVehicle();UpdateCamera();RefreshHeadlights();}
        UpdatePreviewAudio98((float)seconds);
    }
    internal void AdvanceAudioOnly98(double seconds)
    {
        AdvanceHornClock98((float)seconds);
        UpdatePreviewAudio98((float)seconds);
    }
    private void AdvanceHornClock98(float seconds)
    {
        if(HornRemaining<=0)return;
        HornRemaining-=seconds;
        if(HornRemaining<=0){Audio?.ReleaseHorn(HornVoice);HornReleases++;}
    }
    private void UpdatePreviewAudio98(float seconds)
    {
        if(Audio is {} audio)
        {
            audio.SetMasterVolume(SoundVolume);audio.SetSpatialSound(SpatialSound);
            audio.SetListener(Camera.Position,Camera.Forward,Vector3.UnitY);
            // Claude, 2 Dec 2026: the Railyard orbit camera's target is the parked vehicle, so rotating or zooming
            // gives its listener no Doppler speed (original 0x5512d8).
            audio.SetListenerMotionAnchor98(AudioEngine.ListenerMotionAnchor98.Fixed);
            audio.Tick(seconds);
        }
    }
    public int SourceInstanceCount=>Selected is not {} entry?0:Enumerable.Range(0,entry.Template.Parts.Count)
        .Sum(i=>Animation?.PartInstancePoses(i)?.Count??1);
    public void Rotate(float radians)
    {
        Motion.Rotate(radians);
        UpdateCamera();
    }
    public void Zoom(float delta)
    {
        Motion.AdjustZoom(delta);UpdateCamera();
    }
    private void UpdateCamera()
    {
        float length=Selected is {} entry?entry.Template.Offsets.FrontCoupler+entry.Template.Offsets.RearCoupler:5;
        var pose=NativeRailyardCameraPose.Evaluate(Motion.YawFraction,Distance,length);
        Orbit=pose.Yaw;
        Camera.Position=new(pose.Eye.X,pose.Eye.Y,pose.Eye.Z);
        Camera.LookAt(new(pose.Target.X,pose.Target.Y,pose.Target.Z));
    }
    public void Dispose()
    {
        StopHorn(true);Audio?.Dispose();Audio=null;Headlights.Clear();_headlightCoronas.Clear();
        Animation?.ReleaseResources("Railyard preview disposed.");Animation=null;
        foreach(var mesh in _meshes.Values)mesh.Dispose();_meshes.Clear();
        _stockBump98?.Dispose();
        foreach(var texture in _textures.Values)texture.Dispose();_textures.Clear();
        _materials.Clear();Shed.Clear();Vehicle.Clear();
        Shader.Dispose();
    }
}
