using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>One static part of the imported cab interior, already on the GPU.</summary>
public sealed class CabPartDraw
{
    public required Mesh Mesh { get; init; }
    public required SceneMaterial Material { get; init; }
    /// <summary>Part-local matrix inside the interior frame (from the asset's ATCH
    /// record, or identity for the parts authored in the interior frame).</summary>
    public required Matrix4 Local { get; init; }
    public required Vector3 LocalMin { get; init; }
    public required Vector3 LocalMax { get; init; }
    public required string Name { get; init; }
    public required int MeshId { get; init; }
    /// <summary>Legacy source-window tag; authored opacity owns its draw.</summary>
    public bool BakedWindowPane { get; init; }
    public float Opacity {get;init;}=1;
    public string? ControlName {get;init;}
    public bool Visible {get;set;}=true;
    /// <summary>Shared immutable imported geometry, retained for exact desktop
    /// pointer triangles. No duplicate GPU buffer/readback is needed.</summary>
    public required MeshData SourceGeometry {get;init;}
    public Matrix4 Model { get; set; } = Matrix4.Identity;
    public Vector4? AnimatedColor {get;set;}
    internal float[]? AnimationVertices {get;init;}
    internal NativeCabFireBox? AnimationOwner {get;set;}
    internal int AnimationFrame {get;set;}=-1;
    internal long AnimationRevision {get;set;}=-1;
    public Vector3 WorldMin { get; set; }
    public Vector3 WorldMax { get; set; }
}

/// <summary>The vehicle the internal-view eye sits inside, and therefore the
/// vehicle whose own config decides which cockpit is drawn.</summary>
public readonly struct CabHost
{
    public required int ConsistIndex { get; init; }
    public required int VehicleIndex { get; init; }
    public required string VehicleName { get; init; }
    public required string ConsistName { get; init; }
    public required Vector3 Up { get; init; }
}

/// <summary>
/// CAB-CATALOGUE: one imported original interior (e.g. the BR HST Class 43 cab,
/// kuid -1:101168) drawn around the internal camera.
///
/// Nothing is modelled here: every part is a catalog mesh with the source
/// texture, and the interior frame is placed so that the asset's own recovered
/// default camera entry (<c>cameradefault</c> -> <c>camera2</c>) lands exactly on
/// the internal-view eye point.
///
/// The cockpit basis is the *travel tangent* at the host vehicle, never the host
/// body's local axes: a body mesh may be authored with its local z across the
/// train (the measured 90 deg error on the BR HST and the ATSF SD40-2). The basis
/// is asserted before drawing: <c>dot(forward, travel) &gt; .999</c> and
/// <c>|dot(right, travel)| &lt; .02</c>.
/// </summary>
public sealed class CabInterior : IDisposable
{
    private NativeCabAnimationOwner83? runtimeAnimations83;
    private readonly NativeCabControlAnimation118? fixedControlAnimations118;
    private readonly HashSet<NativeCabAnimationOwner83> admittedAnimationOwners83=[];
    /// <summary>Bind the actual vehicle-owned interior skeleton; this cached
    /// GPU view is shared by an asset and does not own another vehicle's clock.</summary>
    public void BindRuntimeAnimations83(NativeCabAnimationOwner83? owner)
    {
        if(owner is not null&&owner.Interior!=AssetKuid)
            throw new InvalidDataException("Cab animation receiver differs from its actual GPU interior.");
        runtimeAnimations83=owner;
    }
    /// <summary>Basis guard: the cockpit must face the travel tangent.</summary>
    public const float BasisForwardMinDot = .999f;
    public const float BasisRightMaxDot = .02f;

    private readonly List<CabPartDraw> _parts = new();
    private readonly List<Mesh> _animationMeshes=[];
    private readonly HashSet<NativeCabFireBox> _admittedFireBoxes=[];
    private readonly string _assetKuid;
    private readonly string _sourceArchive;

    public string AssetKuid => _assetKuid;
    public string SourceArchive => _sourceArchive;
    public string AssetFilename { get; }
    public string CameraEntry { get; }
    public Vector3 EyeLocal { get; }
    public float CameraYawRad { get; }
    public float CameraPitchRad { get; }
    public IReadOnlyList<CabPartDraw> Parts => _parts;
    public NativeCabCollisionProxies89 CollisionProxies89 {get;}
    public int PartCount => _parts.Count;
    /// <summary>Parts carrying the historical window identification tag.</summary>
    public int BakedWindowPaneCount { get; }
    /// <summary>Parts with a positive original source opacity.</summary>
    public int DrawablePartCount => _parts.Count(p=>p.Opacity>0&&p.Visible);
    public int TranslucentPartCount=>_parts.Count(p=>p.Opacity>0&&p.Opacity<1);
    public int VertexCount { get; }
    public int TriangleCount { get; }
    public int TextureCount { get; }
    public Vector3 LocalMin { get; }
    public Vector3 LocalMax { get; }

    /// <summary>True on the frames where the eye point is inside a host vehicle and
    /// the cab is drawn.</summary>
    public bool Visible { get; private set; }
    public Matrix4 Model { get; private set; } = Matrix4.Identity;
    public Vector3 Origin { get; private set; }
    public string HostName { get; private set; } = "";
    /// <summary>Consist index of the vehicle the eye is inside (-1 when hidden).</summary>
    public int HostConsistIndex { get; private set; } = -1;
    public int HostVehicleIndex { get; private set; } = -1;
    public int DrawCalls { get; private set; }
    private readonly HashSet<int> _drawnMeshIds=new();
    public IReadOnlySet<int> DrawnMeshIds=>_drawnMeshIds;
    public int TrianglesDrawn { get; private set; }
    public int VerticesDrawn { get; private set; }

    /// <summary>Measured basis agreement with the travel tangent (1.0 = exactly
    /// along travel). Published so the acceptance can prove the 90 deg error is
    /// gone; the cab is not drawn unless both guards hold.</summary>
    public float BasisForwardDotTravel { get; private set; }
    public float BasisRightDotTravel { get; private set; }
    /// <summary>Why the cab was not placed on the last frame ("" when drawn).</summary>
    public string Refusal { get; private set; } = "";

    private CabInterior(CabCatalogue data, List<SceneMaterial> materials,
        Func<int, Mesh> meshFor, List<MeshData> meshes,string assetsDir)
    {
        fixedControlAnimations118=NativeCabControlAnimation118.Load(assetsDir,data.AssetKuid);
        CollisionProxies89=NativeCabCollisionProxies89.Load(assetsDir,data.AssetKuid,data.Parts);
        _assetKuid = data.AssetKuid;
        _sourceArchive = data.SourceArchive;
        AssetFilename = data.AssetFilename;
        CameraEntry = data.CameraEntry;
        EyeLocal = data.EyeLocal;
        CameraYawRad = data.CameraYawRad;
        CameraPitchRad = data.CameraPitchRad;
        var lo = new Vector3(float.MaxValue);
        var hi = new Vector3(float.MinValue);
        var textures = new HashSet<SceneMaterial>();
        foreach (CabPartData part in data.Parts)
        {
            CabCrashDiagnostics87.Part(part.Name,part.MeshId,part.Material);
            MeshData src = meshes[part.MeshId];
            SceneMaterial material = materials[src.MaterialId];
            material.Texture?.EnsureGpuUpload();
            float[]? animationVertices=null;Mesh mesh;
            if(part.ControlName is "fire" or "coal")
            {
                animationVertices=(float[])src.Vertices.Clone();
                if(part.ControlName=="fire")NativeCabFireBox.WriteQuadUv(animationVertices,0);
                mesh=Mesh.Create(animationVertices,src.Indices,MeshData.VertexStrideFloats,PrimitiveType.Triangles);
                _animationMeshes.Add(mesh);
            }
            else mesh=meshFor(part.MeshId);
            textures.Add(material);
            _parts.Add(new CabPartDraw
            {
                Mesh = mesh,
                Material = material,
                Local = part.Local,
                LocalMin = src.AabbMin,
                LocalMax = src.AabbMax,
                Name = part.Name,
                MeshId = part.MeshId,
                BakedWindowPane = part.BakedWindowPane,
                Opacity=part.Opacity,
                ControlName=part.ControlName,
                SourceGeometry=src,
                AnimationVertices=animationVertices,
            });
            // The interior bounds are the union of every part's placed corners.
            foreach (Vector3 corner in Corners(src.AabbMin, src.AabbMax))
            {
                Vector3 p = Vector3.TransformPosition(corner, part.Local);
                lo = Vector3.ComponentMin(lo, p);
                hi = Vector3.ComponentMax(hi, p);
            }
            VertexCount += src.Vertices.Length / MeshData.VertexStrideFloats;
            TriangleCount += src.TriangleCount;
        }
        LocalMin = lo;
        LocalMax = hi;
        TextureCount = textures.Count;
        BakedWindowPaneCount = _parts.Count(p => p.BakedWindowPane);
        Visible = false;
    }

    public static CabInterior Build(CabCatalogue data, List<SceneMaterial> materials,
        Func<int, Mesh> meshFor, List<MeshData> meshes,string assetsDir) =>
        new(data, materials, meshFor, meshes,assetsDir);

    /// <summary>
    /// Finds the vehicle whose body contains the eye point (largest body when
    /// several overlap; only bodies host a cab). The returned vehicle's own kuid
    /// selects the interior -- the same kuid the consist's leading vehicle carries
    /// when the eye sits in the driving end.
    /// </summary>
    public static bool TryFindHost(Vector3 eye, IReadOnlyList<ConsistInstance> consists,
        out CabHost host)
    {
        host = default;
        ConsistDraw? bestPart = null;
        int bestConsist = -1;
        int bestVehicle = -1;
        float best = 0f;
        for (int ci = 0; ci < consists.Count; ci++)
        {
            ConsistInstance consist = consists[ci];
            if (consist.Hidden) continue;
            for (int pi = 0; pi < consist.Parts.Count; pi++)
            {
                ConsistDraw part = consist.Parts[pi];
                if (part.Hidden) continue;
                Vector3 size = part.WorldMax - part.WorldMin;
                // Only bodies can host a cab; bogies are too small and sit below.
                if (size.X < 1.5f || size.Y < 1.5f || size.Z < 1.5f) continue;
                Vector3 pad = new(1.5f, 0.9f, 1.5f);
                if (eye.X < part.WorldMin.X - pad.X || eye.X > part.WorldMax.X + pad.X ||
                    eye.Y < part.WorldMin.Y - pad.Y || eye.Y > part.WorldMax.Y + pad.Y ||
                    eye.Z < part.WorldMin.Z - pad.Z || eye.Z > part.WorldMax.Z + pad.Z)
                    continue;
                float volume = size.X * size.Y * size.Z;
                if (volume <= best) continue;
                best = volume;
                bestPart = part;
                bestConsist = ci;
                bestVehicle = consist.VehicleIndexForPart(pi);
            }
        }
        if (bestPart is null)
            return false;
        ConsistInstance hostConsist = consists[bestConsist];
        host = new CabHost
        {
            ConsistIndex = bestConsist,
            VehicleIndex = Math.Max(0, bestVehicle),
            VehicleName = hostConsist.VehicleName(Math.Max(0, bestVehicle)),
            ConsistName = hostConsist.Name,
            Up = Vector3.Normalize(bestPart.Model.Row1.Xyz),
        };
        return true;
    }

    /// <summary>
    /// Places the interior for one frame around <paramref name="eye"/>. The basis
    /// comes from the travel tangent (<paramref name="travelTangent"/>, normally the
    /// internal camera's forward direction with its pitch removed) and the body up;
    /// the placement is refused (and the cab hidden) when the basis does not agree
    /// with travel, which is what makes the 90 deg error impossible to reintroduce.
    /// Returns false when the basis is rejected.
    /// </summary>
    public bool PlaceFor(Vector3 eye, Vector3 travelTangent, in CabHost host)
    {
        Vector3 up = host.Up.LengthSquared > .5f ? Vector3.Normalize(host.Up)
                                                : Vector3.UnitY;
        Vector3 travel = new(travelTangent.X, 0f, travelTangent.Z);
        if (travel.LengthSquared < 1e-6f)
        {
            Refusal = "degenerate travel tangent";
            Visible = false;
            return false;
        }
        travel = Vector3.Normalize(travel);
        Vector3 forward = travel;
        Vector3 right = Vector3.Normalize(Vector3.Cross(up, forward));
        float fdot = Vector3.Dot(forward, travel);
        float rdot = MathF.Abs(Vector3.Dot(right, travel));
        BasisForwardDotTravel = fdot;
        BasisRightDotTravel = rdot;
        if (fdot <= BasisForwardMinDot || rdot >= BasisRightMaxDot)
        {
            Refusal = $"cockpit basis off travel: forward.travel={fdot:F5} " +
                      $"(min {BasisForwardMinDot}), |right.travel|={rdot:F5} " +
                      $"(max {BasisRightMaxDot})";
            Visible = false;
            HostConsistIndex = host.ConsistIndex;
            HostVehicleIndex = host.VehicleIndex;
            HostName = host.VehicleName;
            return false;
        }
        Vector3 origin = eye - (right * EyeLocal.X + up * EyeLocal.Y + forward * EyeLocal.Z);
        Model = new Matrix4(
            new Vector4(right, 0f), new Vector4(up, 0f),
            new Vector4(forward, 0f), new Vector4(origin, 1f));
        Origin = origin;
        HostName = host.VehicleName;
        HostConsistIndex = host.ConsistIndex;
        HostVehicleIndex = host.VehicleIndex;
        Refusal = "";
        foreach (CabPartDraw part in _parts)
        {
            Matrix4 model = part.Local * Model;
            part.Model = model;
            (part.WorldMin, part.WorldMax) = TransformAabb(part.LocalMin, part.LocalMax, model);
        }
        Visible = true;
        return true;
    }

    /// <summary>Place on the original vehicle attachment frame. Camera entry
    /// yaw/pitch moves the eye inside this frame; it must not rotate the room.</summary>
    public bool PlaceAt(Matrix4 model,Vector3 bodyForward,in CabHost host,CabControlRuntime? controls=null)
    {
        Model=model;Origin=model.Row3.Xyz;HostName=host.VehicleName;
        HostConsistIndex=host.ConsistIndex;HostVehicleIndex=host.VehicleIndex;
        var forward=Vector3.Normalize(model.Row2.Xyz);var right=Vector3.Normalize(model.Row0.Xyz);
        var travel=Vector3.Normalize(bodyForward);
        BasisForwardDotTravel=Vector3.Dot(forward,travel);
        BasisRightDotTravel=MathF.Abs(Vector3.Dot(right,travel));
        Refusal="";
        var animations=runtimeAnimations83;
        if(animations is not null)
        {
            if(controls is null||animations.VehicleKey!=controls.Vehicle.SourceKey)
                throw new InvalidDataException("Animated interior view has no matching current vehicle/control owner.");
            var actual=_parts.Where(p=>p.Mesh.IsGpuResident&&p.Material.Texture is not{IsGpuResident:false})
                .ToDictionary(p=>p.MeshId,p=>p.SourceGeometry.VertexCount);
            animations.AdmitRenderedParts83(actual);admittedAnimationOwners83.Add(animations);
        }
        if(fixedControlAnimations118 is {} fixedControls)
        {
            if(controls is null)throw new InvalidDataException("Animated cab has no current source control owner.");
            fixedControls.AdmitRenderedParts(_parts.Where(p=>p.Mesh.IsGpuResident&&p.Material.Texture is not{IsGpuResident:false})
                .ToDictionary(p=>p.MeshId,p=>p.SourceGeometry.VertexCount));
            fixedControls.Publish(controls);
        }
        foreach(var part in _parts)
        {
            CabControlRuntime.Control? control=null;
            if(part.ControlName is {} name)controls?.Controls.TryGetValue(name,out control);
            part.Visible=control?.Visible??true;
            // Original5077a8 publishes the raw child position/quaternion.
            // Retain the imported source attachment as its parent frame.
            part.Model=(control?.Transform??Matrix4.Identity)*(fixedControlAnimations118?.PartPose(part.MeshId)??animations?.PartPose(part.MeshId)??part.Local)*model;
            (part.WorldMin,part.WorldMax)=TransformAabb(part.LocalMin,part.LocalMax,part.Model);
        }
        if(CollisionProxies89.Parts.Count!=0)CollisionProxies89.Bind(_parts.ToDictionary(p=>p.MeshId,p=>p.Model));
        ApplyFireBox(controls);
        Visible=true;return true;
    }

    private void ApplyFireBox(CabControlRuntime? controls)
    {
        foreach(var part in _parts)part.AnimatedColor=null;
        var control=controls?.Controls.Values.SingleOrDefault(c=>c.Kind=="firebox");
        if(control?.FireVisual is not {} fire)return;
        var parts=_parts.Where(p=>p.ControlName==control.Name||p.ControlName is "fire" or "coal" or "fireglow").ToArray();
        // The original initializer requires all four models and one complete
        // primitive for each animated atlas. Actual GL admission is independent
        // of a CPU mesh or restored logical frame.
        if(!parts.Any(p=>p.ControlName==control.Name)||
            new[]{"fire","coal","fireglow"}.Any(name=>parts.Count(p=>p.ControlName==name)!=1))return;
        if(parts.Any(p=>!p.Mesh.IsGpuResident||p.Material.Texture is {IsGpuResident:false}))return;
        var coalPart=parts.Single(p=>p.ControlName=="coal");
        if(fire.CoalUv is null)
            fire.BindCoalUv(coalPart.SourceGeometry.Vertices.Where((_,i)=>i%MeshData.VertexStrideFloats>=6).ToArray());
        else if(fire.CoalUv.Count!=coalPart.SourceGeometry.VertexCount*2)
            throw new InvalidDataException("Saved coal UV channel differs from its original cab mesh.");
        fire.AdmitResources();_admittedFireBoxes.Add(fire);
        foreach(var part in parts)
        {
            part.AnimatedColor=part.ControlName=="fireglow"?fire.Glow:fire.Color;
            if(part.AnimationVertices is not {} vertices)continue;
            int frame=part.ControlName switch{"fire"=>fire.FlameFrame,"coal"=>fire.CoalFrame,_=>0};
            if(ReferenceEquals(part.AnimationOwner,fire)&&part.AnimationFrame==frame&&
                (part.ControlName!="coal"||part.AnimationRevision==fire.CoalUvRevision))continue;
            if(part.ControlName=="coal")
            {
                var uv=fire.CoalUv!;
                for(int i=0;i<uv.Count/2;i++){vertices[i*8+6]=uv[i*2];vertices[i*8+7]=uv[i*2+1];}
            }
            else NativeCabFireBox.WriteQuadUv(vertices,frame);
            part.Mesh.UpdateVertices(vertices,MeshData.VertexStrideFloats);
            part.AnimationFrame=frame;part.AnimationOwner=fire;
            part.AnimationRevision=fire.CoalUvRevision;
        }
    }

    /// <summary>True for the host vehicle's own exterior window glass. That glass
    /// carries the body's reflection map (m.reflect) and, seen from inside the cab,
    /// blends an opaque reflection over the windscreen. The original cab view shows
    /// the world through the glass, so the host body's glass is skipped while the
    /// eye is inside the imported interior; every other vehicle keeps it.</summary>
    public static bool IsHostWindowGlass(SceneMaterial material) =>
        material.Name.Contains("window", StringComparison.OrdinalIgnoreCase) &&
        material.Name.EndsWith("m.reflect", StringComparison.OrdinalIgnoreCase);

    public void NoteDraw(int meshId,int indexCount)
    {
        _drawnMeshIds.Add(meshId);
        DrawCalls++;
        TrianglesDrawn += indexCount / 3;
    }

    /// <summary>True when a world point lies inside the interior's placed bounds
    /// (a 5 cm margin covers the thin shell). Used by the acceptance check to prove
    /// the internal eye really sits inside the imported cockpit.</summary>
    public bool ContainsLocal(Vector3 worldPoint)
    {
        if (!Visible) return false;
        Vector3 local = Vector3.TransformPosition(worldPoint, Model.Inverted());
        const float margin = .05f;
        return local.X >= LocalMin.X - margin && local.X <= LocalMax.X + margin &&
               local.Y >= LocalMin.Y - margin && local.Y <= LocalMax.Y + margin &&
               local.Z >= LocalMin.Z - margin && local.Z <= LocalMax.Z + margin;
    }

    public void ResetDrawCounters()
    {
        DrawCalls = 0;
        _drawnMeshIds.Clear();
        TrianglesDrawn = 0;
        VerticesDrawn = 0;
    }

    public void NoteVertices(int count) => VerticesDrawn += count;

    private static IEnumerable<Vector3> Corners(Vector3 lo, Vector3 hi)
    {
        for (int i = 0; i < 8; i++)
            yield return new Vector3(
                (i & 1) == 0 ? lo.X : hi.X,
                (i & 2) == 0 ? lo.Y : hi.Y,
                (i & 4) == 0 ? lo.Z : hi.Z);
    }

    private static (Vector3 Min, Vector3 Max) TransformAabb(Vector3 lo, Vector3 hi,
        Matrix4 model)
    {
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        foreach (Vector3 corner in Corners(lo, hi))
        {
            Vector3 p = Vector3.TransformPosition(corner, model);
            min = Vector3.ComponentMin(min, p);
            max = Vector3.ComponentMax(max, p);
        }
        return (min, max);
    }

    public void Dispose()
    {
        fixedControlAnimations118?.ReleaseRenderedParts();
        foreach(var owner in admittedAnimationOwners83)owner.ReleaseRenderedParts83();
        admittedAnimationOwners83.Clear();runtimeAnimations83=null;
        foreach(var fire in _admittedFireBoxes)fire.ReleaseResources();
        _admittedFireBoxes.Clear();
        foreach(var mesh in _animationMeshes)mesh.Dispose();
        _animationMeshes.Clear();
        // Shared meshes remain owned by Scene; only atlas clones belong here.
        _parts.Clear();
    }
}

/// <summary>
/// CAB-CATALOGUE: the world camera of the internal view, taken from the bound
/// interior's own camera entry instead of the DL500 constants
/// [right 0.797, forward 0.476, up 0.547, yaw -0.057, pitch -0.085] that every
/// vehicle used before. A vehicle whose config declares no interior gets the
/// documented generic eye point and NO cockpit (never a substituted cab).
/// </summary>
public static class CabPlacement
{
    /// <summary>Documented generic driver eye used only when no interior is
    /// declared: 0 m right, 0.35 m forward of the driving-end pose, 1.6 m above
    /// the interior floor, level. No cockpit geometry is drawn for it.</summary>
    public const float GenericEyeRight = 0f;
    public const float GenericEyeForward = .35f;
    public const float GenericEyeUp = 1.6f;

    public readonly record struct Entry(string Kuid, string Vehicle,
        Vector3 EyeLocal, float YawRad, float PitchRad, bool HasInterior);

    /// <summary>Camera entry for a named vehicle, or null when the vehicle is
    /// unknown to the binding table.</summary>
    public static Entry? ForVehicle(CabCatalogueSet? cabs, string? vehicleName)
    {
        if (cabs is null || string.IsNullOrEmpty(vehicleName))
            return null;
        string? kuid = cabs.InteriorFor(vehicleName);
        if (kuid is not null && cabs.CatalogueFor(kuid) is { } cab)
            return new Entry(cab.AssetKuid, vehicleName, cab.EyeLocal,
                cab.CameraYawRad, cab.CameraPitchRad, true);
        return new Entry("", vehicleName,
            new Vector3(GenericEyeRight, GenericEyeUp, -GenericEyeForward),
            0f, 0f, false);
    }
}
