using OpenTK.Mathematics;



namespace TrainzLab.Assets;



public sealed class SectionInfo

{

    public int H { get; init; }

    public int V { get; init; }

    public float WorldX { get; init; }

    public float WorldY { get; init; }

    public int VertexStart { get; init; }

    public int VertexCount { get; init; }

    public int IndexStart { get; init; }

    public float HeightMin { get; init; }

    public float HeightMax { get; init; }

}



/// <summary>terrain.bin (unchanged v0 schema): f32 [V][9] pos nrm rgb, then u32 [I].

/// The v2 map manifest carries no counts, so V/I and the 73x73 section grid are

/// recovered from the binary (see AssetLoader.LoadTerrain).</summary>

public sealed class TerrainData

{

    public const int VertexStrideFloats = 9;   // pos3 + normal3 + rgb3

    public required float[] Vertices { get; init; }

    public required uint[] Indices { get; init; }

    public required List<SectionInfo> Sections { get; init; }

    public float HeightMin { get; init; }

    public float HeightMax { get; init; }



    public int VertexCount => Vertices.Length / VertexStrideFloats;



    /// <summary>

    /// Height on the actual rendered terrain triangles, or null outside the

    /// loaded sections. Roads use this to avoid cutting through grid diagonals.

    /// </summary>

    // CPU-build-only index: terrain/section XZ cannot change while a scene's
    // spline build owns this scope. Outside it, retain the ordinary mutable
    // terrain/editor lookup. Height values are always read from live arrays.
    [ThreadStatic] private static HeightLookup20261106? _heightLookup20261106;
    internal IDisposable IndexHeightSamples20261106()=>new HeightScope20261106(this);
    // fix8 (7 Nov 2026, Rosworth free-roam lag): outside the spline-build scope every height sample scanned ALL
    // terrain sections in list order. The free-roam compass and camera sample thousands of points per frame, so on
    // Rosworth's large board set areas whose sections come late in the list lagged hard (only while roaming).
    // A persistent index with the same 720 m cell candidate lists (original section order kept) is now used for
    // every sample; the per-section test is unchanged, so results are identical. Rebuilt if the section list or
    // vertex array is replaced; unusual non-orthogonal layouts keep the full scan exactly as before.
    private sealed class PersistentHeightIndex929
    {
        internal required HeightLookup20261106? Lookup;
        internal required List<SectionInfo> Sections;
        internal required int Count;
        internal required float[] Vertices;
    }
    private PersistentHeightIndex929? _persistentHeightIndex929;
    private SectionInfo[]? HeightCandidates929(float x,float z)
    {
        if(!float.IsFinite(x)||!float.IsFinite(z))return null;
        var scoped=_heightLookup20261106;
        HeightLookup20261106? index;
        if(scoped is not null&&ReferenceEquals(scoped.Owner,this))index=scoped;
        else
        {
            var held=_persistentHeightIndex929;
            if(held is null||!ReferenceEquals(held.Sections,Sections)||held.Count!=Sections.Count||!ReferenceEquals(held.Vertices,Vertices))
            {
                var built=new HeightLookup20261106(this);
                held=new PersistentHeightIndex929{Lookup=built.Valid?built:null,Sections=Sections,Count=Sections.Count,Vertices=Vertices};
                _persistentHeightIndex929=held;
            }
            index=held.Lookup;
        }
        if(index is null)return null;
        return index.Cells.GetValueOrDefault(((int)MathF.Floor(x/720f),(int)MathF.Floor(z/720f)))??Array.Empty<SectionInfo>();
    }
    private sealed class HeightScope20261106:IDisposable
    {
        private readonly HeightLookup20261106? previous=_heightLookup20261106;
        internal HeightScope20261106(TerrainData owner){var index=new HeightLookup20261106(owner);_heightLookup20261106=index.Valid?index:null;}
        public void Dispose()=>_heightLookup20261106=previous;
    }
    private sealed class HeightLookup20261106
    {
        internal readonly TerrainData Owner;
        internal bool Valid {get;private set;}=true;
        internal readonly Dictionary<(int,int),SectionInfo[]> Cells=[];
        internal HeightLookup20261106(TerrainData owner)
        {
            Owner=owner;var cells=new Dictionary<(int,int),List<SectionInfo>>();
            foreach(var sec in owner.Sections)
            {
                if(sec.VertexCount!=73*73)continue;
                int p=sec.VertexStart*VertexStrideFloats,c=p+VertexStrideFloats,r=p+73*VertexStrideFloats;
                float x=owner.Vertices[p],z=owner.Vertices[p+2];
                bool cx=MathF.Abs(owner.Vertices[c]-x)>=MathF.Abs(owner.Vertices[c+2]-z);
                bool cz=MathF.Abs(owner.Vertices[r]-x)>=MathF.Abs(owner.Vertices[r+2]-z);
                float dc=cx?owner.Vertices[c]-x:owner.Vertices[c+2]-z,dr=cz?owner.Vertices[r]-x:owner.Vertices[r+2]-z;
                if(MathF.Abs(dc)<.001f||MathF.Abs(dr)<.001f)continue;
                // Unusual non-orthogonal layouts retain the original path.
                if(cx==cz){Valid=false;return;}
                float dx=cx?dc:dr,dz=cx?dr:dc;
                float xa=x-.5f*dx,xb=x+72.5f*dx,za=z-.5f*dz,zb=z+72.5f*dz;
                for(int ix=(int)MathF.Floor(MathF.Min(xa,xb)/720f);ix<=(int)MathF.Floor(MathF.Max(xa,xb)/720f);ix++)
                for(int iz=(int)MathF.Floor(MathF.Min(za,zb)/720f);iz<=(int)MathF.Floor(MathF.Max(za,zb)/720f);iz++)
                {if(!cells.TryGetValue((ix,iz),out var list))cells[(ix,iz)]=list=[];list.Add(sec);}
            }
            foreach(var pair in cells)Cells.Add(pair.Key,pair.Value.ToArray());
        }
    }
    public float? SampleSurfaceHeight(float x, float z) => SampleHeight(x, z, true);



    /// <summary>Bilinear height by default; optionally use the rendered triangles.</summary>

    public float? SampleHeight(float x, float z, bool renderedSurface = false)
        => SampleGridHeight98(x,z,renderedSurface,false);

    internal float? SampleNativeSurveyorHeight98(float x,float z)
        => SampleGridHeight98(x,z,false,true);

    internal void PrepareSplineHeightIndex98() => _ = HeightCandidates929(0f,0f);

#if TRAINZLAB_SURVEYOR_90S1
    [ThreadStatic] private static SplineSectionScope98? _splineSectionScope98;

    internal IDisposable ObserveSplineSections98(HashSet<SectionInfo> sections)
        => new SplineSectionScope98(this, sections);

    internal void RecordSplineSection98(SectionInfo section)
    {
        if (_splineSectionScope98 is { } scope && ReferenceEquals(scope.Owner, this))
            scope.Sections.Add(section);
    }

    private sealed class SplineSectionScope98 : IDisposable
    {
        private readonly SplineSectionScope98? _previous = _splineSectionScope98;
        internal TerrainData Owner { get; }
        internal HashSet<SectionInfo> Sections { get; }

        internal SplineSectionScope98(TerrainData owner, HashSet<SectionInfo> sections)
        {
            Owner = owner;
            Sections = sections;
            _splineSectionScope98 = this;
        }

        public void Dispose()
        {
            if (!ReferenceEquals(_splineSectionScope98, this))
                throw new InvalidOperationException("Spline terrain observation must end on its owning thread and scope.");
            _splineSectionScope98 = _previous;
        }
    }
#endif

    private float? SampleGridHeight98(float x,float z,bool renderedSurface,bool nativeSurveyor)
    {

        const int grid = 73;

        // fix8: candidates from the persistent index (no per-call enumerator); null = original full scan.

        SectionInfo[]? candidates929=HeightCandidates929(x,z);

        int candidateCount929=candidates929?.Length??Sections.Count;

        for (int candidate929=0;candidate929<candidateCount929;candidate929++)

        {

            SectionInfo sec=candidates929 is not null?candidates929[candidate929]:Sections[candidate929];

            if (sec.VertexCount != grid * grid)

                continue;

            int vs = sec.VertexStart * VertexStrideFloats;

            float x0 = Vertices[vs], z0 = Vertices[vs + 2];

            int vx = vs + VertexStrideFloats;

            int vz = vs + grid * VertexStrideFloats;

            bool cx = MathF.Abs(Vertices[vx] - x0) >= MathF.Abs(Vertices[vx + 2] - z0);

            float dcx = cx ? Vertices[vx] - x0 : Vertices[vx + 2] - z0;

            bool cz = MathF.Abs(Vertices[vz] - x0) >= MathF.Abs(Vertices[vz + 2] - z0);

            float dcz = cz ? Vertices[vz] - x0 : Vertices[vz + 2] - z0;

            if (MathF.Abs(dcx) < 1e-3f || MathF.Abs(dcz) < 1e-3f)

                continue;

            float u = (cx ? x - x0 : z - z0) / dcx;

            float w = (cz ? x - x0 : z - z0) / dcz;

            if (renderedSurface && (u < 0f || w < 0f || u > grid - 1 || w > grid - 1))

                continue;

            if (u < -0.5f || u > grid - 0.5f || w < -0.5f || w > grid - 0.5f)

                continue;

            if(nativeSurveyor)
            {
                // Normalize onto the next board at the east/south edge, as
                // the original terrain lookup does before its bilinear sample.
                if(u<0f||w<0f||u>=grid-1||w>=grid-1)continue;
            }
            else
            {
                u = Math.Clamp(u, 0f, grid - 1.001f);
                w = Math.Clamp(w, 0f, grid - 1.001f);
            }

            int iu = (int)u, iw = (int)w;

            float du = u - iu, dw = w - iw;

#if TRAINZLAB_SURVEYOR_90S1
            RecordSplineSection98(sec);
#endif
            float H(int r, int c) => Vertices[

                (sec.VertexStart + r * grid + c) * VertexStrideFloats + 1];

            float h00 = H(iw, iu), h10 = H(iw, iu + 1);

            float h01 = H(iw + 1, iu), h11 = H(iw + 1, iu + 1);

            if(nativeSurveyor)
            {
                // Original classic board height receiver 0x1c7344.
                float north=h00+(h10-h00)*du;
                float south=h01+(h11-h01)*du;
                return north+(south-north)*dw;
            }
            if (renderedSurface)

            {

                int cell = sec.IndexStart + (iw * (grid - 1) + iu) * 6;

                for (int tri = 0; tri < 2; tri++)

                {

                    int a = (int)Indices[cell + tri * 3] * VertexStrideFloats;

                    int b = (int)Indices[cell + tri * 3 + 1] * VertexStrideFloats;

                    int c = (int)Indices[cell + tri * 3 + 2] * VertexStrideFloats;

                    float bx = Vertices[b] - Vertices[a], bz = Vertices[b+2] - Vertices[a+2];

                    float cx2 = Vertices[c] - Vertices[a], cz2 = Vertices[c+2] - Vertices[a+2];

                    float px = x - Vertices[a], pz = z - Vertices[a+2];

                    float den = bx * cz2 - bz * cx2;

                    if (MathF.Abs(den) < 1e-6f) continue;

                    float wb = (px * cz2 - pz * cx2) / den;

                    float wc = (bx * pz - bz * px) / den;

                    if (wb >= -0.001f && wc >= -0.001f && wb + wc <= 1.001f)

                        return Vertices[a+1] * (1f-wb-wc) + Vertices[b+1] * wb + Vertices[c+1] * wc;

                }

            }

            return (h00 + (h10 - h00) * du) * (1f - dw) +

                   (h01 + (h11 - h01) * du) * dw;

        }

        return null;

    }

}



/// <summary>Material row from the catalog manifest. Textures are catalog-relative.</summary>

public sealed class MaterialData

{

    public required int Id { get; init; }

    public required string Name { get; init; }

    public string? Texture { get; init; }

    public Vector4 BaseColor { get; init; } = Vector4.One;

    public bool DoubleSided { get; init; }

    internal bool UnlitAlphaSurface98 { get; init; }
    internal bool AmbientOnly98 { get; init; }
    internal bool SuppressSunShadow98 { get; init; }

    internal ClassicSceneryLighting98? ClassicLighting98 { get; init; }
    internal string? GeneratedBallastNormal98 { get; init; }
    internal bool GeneratedBumpRail98 { get; init; }
    internal TrainzLab.Engine.WorldMaterialFinish97f12? InstalledSceneryFinish98 { get; init; }

}



/// <summary>track.bin TLTR v4 / fences.bin / wires.bin / trees.bin: vertex graph

/// with edges and junction flags.</summary>

public sealed class TrackData

{

    public const int VertexStrideFloats = 3;

    public required float[] Vertices { get; init; }

    public required uint[] Edges { get; init; }

    public required uint[] Junctions { get; init; }

    public float TotalLength { get; init; }

    public float MinEdgeLength { get; init; }

    public float MaxEdgeLength { get; init; }



    public int VertexCount => Vertices.Length / VertexStrideFloats;

    public int EdgeCount => Edges.Length / 2;



    public Vector3 Vertex(int i) =>

        new(Vertices[i * 3], Vertices[i * 3 + 1], Vertices[i * 3 + 2]);

}



/// <summary>HLST v1 style run (report 19 Â§1.1): a run of the paired TLTR vertex

/// array carrying one style kuid. Runs are ordered and cover every vertex.</summary>

public sealed class SplineStyleRun

{

    public int VertexStart { get; init; }

    public int VertexCount { get; init; }

    public int KuidContent { get; init; }

    public int KuidUser { get; init; }

    public string Kuid => $"{KuidUser}:{KuidContent}";

}



/// <summary>One catalog mesh of a spline/bridge asset (catalog/spline_assets.json).</summary>

public sealed class SplineAssetMeshInfo

{

    public required int MeshId { get; init; }

    public float LengthM { get; init; }

    public required string File { get; init; }

}



/// <summary>spline_assets.json entry: kuid -> class / spline flag / segment length /

/// mesh ids (report 19 Â§3). Meshes keep the asset config order.</summary>

public sealed class SplineAssetInfo

{

    internal bool UsesImportedSplineRoles98 { get; init; }
    internal bool FitLegacyBentRoadBody98 { get; set; }
    internal bool RigidLegacyRoad98 { get; init; }
    internal ExternalSplineLodAsset98? LocalDistanceLod98 { get; set; }
    internal bool RuntimeOnlyStock98 { get; set; }
    internal bool RigidLegacyOther98 { get; init; }
    internal bool? VisibleOnMinimap98 { get; init; }
    internal ClassicRoadTrafficDefinition98? RoadTraffic98 { get; set; }

    /// <summary>Original legacy ChunkyTrack inputs and generated-surface

    /// materials, from the versioned original config/texture catalog.</summary>

    public SourceChunkyTrackProfile? ChunkyTrack { get; init; }

    /// <summary>Original legacy spline config's grounded scalar. Its positive

    /// value is added by 0x117160 after curve/terrain height selection. Null

    /// means that this source contract has not been supplied for the asset.</summary>

    public float? GroundedOffsetM { get; init; }

    /// <summary>Original spline flag is_silent; suppresses generic clatter.</summary>

    public bool Silent { get; init; }

    public required string Kuid { get; init; }

    public string SourceType { get; init; } = "";

    public int? CarriedTrackContent { get; init; }

    internal string? CarriedClass97f11 { get; init; }
    internal bool? IsTrack97f11 { get; init; }
    internal bool? IsRoadSnap98 { get; init; }
    internal bool IsTunnelSnap98 { get; init; }
    internal bool[] BridgeLaneDirections98 { get; init; } = [];
    internal LocalBridgeDefinition98? LocalBridge98 { get; init; }
    internal bool InvisibleInDriver98 { get; init; }

    public required string Class { get; init; }

    public bool Spline { get; init; }

    public float SegmentLengthM { get; init; }

    public required string Username { get; init; }

    public required List<SplineAssetMeshInfo> Meshes { get; init; }

    public Dictionary<string, List<SplineAssetMeshInfo>> Roles { get; init; } = new();

    public int Upright { get; init; }

}



public sealed record SourceChunkyTrackProfile(float Period, float[] Profile,

    int BallastMaterialId, int RailMaterialId)
{
    internal string? BallastNormal98 { get; init; }
    internal bool BumpBallast98 => BallastNormal98 is not null;
}



/// <summary>One shared mesh from catalog/meshes.bin; interleaved pos3 nrm3 uv2 (GL).</summary>

public sealed class MeshData

{

    public const int VertexStrideFloats = 8;

    public required string Name { get; init; }

    public required float[] Vertices { get; init; }

    public required uint[] Indices { get; init; }

    public int MaterialId { get; init; }

    public Vector3 AabbMin { get; init; }

    public Vector3 AabbMax { get; init; }



    public int VertexCount => Vertices.Length / VertexStrideFloats;

    public int TriangleCount => Indices.Length / 3;

}



/// <summary>One ground-splat layer of one terrain vertex (ground_layers.bin TLGL v1).</summary>

public readonly struct GroundLayer

{

    public ushort TextureIndex { get; init; }

    public byte Weight { get; init; }

    public byte Rotation { get; init; }

}



/// <summary>ground.bin TLGT v1 + ground_layers.bin TLGL v1: per-terrain-vertex ground

/// palette / blend layers. Index arrays are vertex-aligned with terrain.bin.</summary>

public sealed class GroundData

{

    public required List<string> Palette { get; init; }

    public required int[] PaletteMaterials { get; init; }

    public required ushort[] Indices { get; init; }

    private GroundLayer[][] _layers97f11 = Array.Empty<GroundLayer[]>();
    internal Lazy<GroundLayer[][]>? DeferredLayers97f11 { get; init; }
    internal byte[]? PackedLayers98 { get; init; }
    public required GroundLayer[][] Layers
    {
        get => DeferredLayers97f11?.Value ?? _layers97f11;
        init => _layers97f11 = value;
    }

    public int NoTextureIndex { get; init; } = 65535;

}



/// <summary>Material ids referenced by the map manifest trackMaterials block.</summary>

public sealed class TrackMaterialIds

{

    public required int Rail { get; init; }

    public required int Sleeper { get; init; }

    public required int Ballast { get; init; }

}



/// <summary>Material ids referenced by the map manifest structures block.</summary>

public sealed class StructureMaterialIds

{

    public required int BridgeStone { get; init; }

    public required int BridgeSteel { get; init; }

    public required int Portal { get; init; }

    public required int Road { get; init; }

}



/// <summary>Legacy bridges.bin TLBR v1 entry: track vertex endpoints + kind + kuid.</summary>

public sealed class BridgeSpan

{

    public int StartVertex { get; init; }

    public int EndVertex { get; init; }

    /// <summary>0 = stone, 1 = steel.</summary>

    public int Kind { get; init; }

    public int KuidContent { get; init; }

    public int KuidUser { get; init; }

}



/// <summary>bridges2.bin TLB2 v1 span (report 19 Â§5): a contiguous run of

/// track.bin vertices + kind + kuid + rail/terrain level at both ends.</summary>

public sealed class BridgeSpan2

{

    public int StartVertex { get; init; }

    public int VertexCount { get; init; }

    /// <summary>Legacy TLB2 diagnostic class. Native Highland spans carry the authored structure type.</summary>

    public int Kind { get; init; }

    internal string? HighlandSourceType98 { get; init; }

    public int KuidContent { get; init; }

    public int KuidUser { get; init; }

    public float RailZStart { get; init; }

    public float RailZEnd { get; init; }

    public float TerrainZStart { get; init; }

    public float TerrainZEnd { get; init; }

    public float LengthM { get; init; }

    public string Kuid => $"{KuidUser}:{KuidContent}";

}



/// <summary>TLPT v1 uses a legacy X-forward heading; v2 preserves source model yaw.</summary>

public sealed class PortalPlacement

{

    public bool SourceDerived { get; init; }

    public Vector3 Position { get; init; }

    public float YawRad { get; init; }

    public int KuidContent { get; init; }

    public int KuidUser { get; init; }

    public Vector3 TubeDirection => SourceDerived

        ? new Vector3(-MathF.Sin(YawRad), 0f, -MathF.Cos(YawRad))

        : new Vector3(MathF.Cos(YawRad), 0f, MathF.Sin(YawRad));

}



/// <summary>One entry of scenery.bin TLSP v2. meshId indexes the catalog meshes.</summary>

public sealed class SceneryPlacementData

{

    public int MeshId { get; init; }

    public Vector3 Position { get; init; }

    public float YawDeg { get; init; }

    public float Scale { get; init; } = 1f;

    public string Name { get; init; } = "";

    public bool SourceAttached { get; init; }

    internal bool SurveyorOnly98 { get; init; }
    internal Quaternion? NativeSceneryOrientation98 { get; init; }
    internal int? IndustryRecordOffset98 { get; init; }
    internal string? IndustryBone98 { get; init; }
    internal Matrix4? IndustryIdlePose98 { get; init; }

}



public sealed class ConsistPartData

{

    /// <summary>Derived source GEOM.parent/SKEL rest frame; not serialized save state.</summary>

    public VehicleBoneBinding? BoneBinding {get;set;}

    public Matrix4 BoneMatrix {get;set;}=Matrix4.Identity;

    internal Matrix4? PreviewMount98 { get; init; }
    internal bool QueueInstanceCargo98 { get; init; }

    /// <summary>Derived original body-mesh contacts; never serialized save state.</summary>

    public Vector3? OriginalContact0 { get; set; }

    public Vector3? OriginalContact1 { get; set; }

    public float? OriginalCouplerFront { get; set; }

    public float? OriginalCouplerRear { get; set; }

    public int MeshId { get; init; }

    public required string Name { get; init; }

    public bool IsBogey { get; init; }

    /// <summary>Vehicle-local offset, converted to GL (x, z, -y) at load time.</summary>

    public Vector3 Offset { get; init; }

    public float YawDeg { get; init; }

}



public sealed class ConsistVehicleData

{

    public required string Name { get; init; }

    /// <summary>Original asset identity, independent of the authored instance name.</summary>

    public string? TraincarKuid { get; init; }

    internal TrainzLab.Engine.VehiclePhysicsSpec? PreparedPhysics98 { get; init; }

    public Vector3 Position { get; init; }

    public float WorldYawDeg { get; init; }

    public required List<ConsistPartData> Parts { get; init; }

    /// <summary>Exact track.bin edge from the saved source handle/coordinate.</summary>

    public int? SourceEdge { get; set; }

    /// <summary>Exact authored handle/distance/facing input, not a fitted edge pose.</summary>

    public AuthoredVehicleSeed? AuthoredSeed { get; set; }
    internal string? AuthoredRunningNumber98 { get; init; }

}



/// <summary>One consist of consists.bin TLCP v2. Vehicle positions are world GL.

/// WorldYawDeg already carries the consist-list car-dir reversals (report 19 Â§4);

/// render it through ConsistLayout.RenderYawDeg, never raw.</summary>

public sealed class ConsistInfo

{

    public required string Name { get; init; }

    public Vector3 Position { get; init; }

    public float WorldYawDeg { get; init; }

    public required List<ConsistVehicleData> Vehicles { get; init; }

}



/// <summary>Decoded PNG pixels, RGBA8, retained on the CPU until uploaded to GL.</summary>

public sealed class TextureImage
{
    public required string Path { get; init; }
    internal string? ClassicSceneryTile98 { get; set; }

    public required int Width { get; init; }

    public required int Height { get; init; }

    private byte[]? _rgba922;
    private readonly object _pixelGate922=new();
    internal string? SourcePngPath922 {get;init;}
    internal string? SourcePngSha256922 {get;init;}
    public bool CpuPixelsResident922 {get{lock(_pixelGate922)return _rgba922 is not null;}}
    public required byte[] Rgba
    {
        get
        {
            lock(_pixelGate922)
            {
                return _rgba922 ??= ReadTexturePixels97f11();
            }
        }
        init=>_rgba922=value??throw new ArgumentNullException(nameof(value));
    }
    internal byte[] ReadUnretainedPixels97f11()
    {
        lock (_pixelGate922)
            if (_rgba922 is { } pixels) return pixels;
        return ReadTexturePixels97f11();
    }

    private byte[] ReadTexturePixels97f11()
    {
        if(SourcePngPath922 is not{} path||SourcePngSha256922 is not{} hash)throw new InvalidDataException("Texture has no retained pixels or exact reconstructible source.");
        byte[] png=File.ReadAllBytes(path);
        if(!Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(png)).Equals(hash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Source texture changed after admission: "+Path);
        var image=StbImageSharp.ImageResult.FromMemory(png,StbImageSharp.ColorComponents.RedGreenBlueAlpha);
        if(image.Width!=Width||image.Height!=Height||image.Data.Length!=checked(Width*Height*4))throw new InvalidDataException("Source texture dimensions changed after admission: "+Path);
        return image.Data;
    }

    internal void ReleaseReconstructiblePixels922()
    {
        if(SourcePngPath922 is null||SourcePngSha256922 is null)return;
        lock(_pixelGate922)_rgba922=null;
    }
    public bool HasAlpha { get; init; }

}



public sealed record AssetCounts

{

    public int Meshes { get; init; }

    public int Materials { get; init; }

    public int Textures { get; init; }

    public int Strings { get; init; }

    public int TerrainVertices { get; init; }

    public int TerrainIndices { get; init; }

    public int TrackVertices { get; init; }

    public int TrackEdges { get; init; }

    public int TrackJunctions { get; init; }

    public int RoadsVertices { get; init; }

    public int RoadsEdges { get; init; }

    public int RoadsJunctions { get; init; }

    public int FencesVertices { get; init; }

    public int FencesEdges { get; init; }

    public int FencesJunctions { get; init; }

    public int WiresVertices { get; init; }

    public int WiresEdges { get; init; }

    public int WiresJunctions { get; init; }

    public int TreesVertices { get; init; }

    public int TreesEdges { get; init; }

    public int TreesJunctions { get; init; }

    public int TrackStyleRuns { get; init; }

    public int RoadsStyleRuns { get; init; }

    public int FencesStyleRuns { get; init; }

    public int WiresStyleRuns { get; init; }

    public int TreesStyleRuns { get; init; }

    public int Bridges { get; init; }

    public int LegacyBridges { get; init; }

    public int Portals { get; init; }

    public int GroundVertices { get; init; }

    public int GroundPalette { get; init; }

    public int SceneryPlacements { get; init; }

    public int Consists { get; init; }

    public int ConsistVehicles { get; init; }

    public int ConsistParts { get; init; }

    public int SplineAssets { get; init; }

}



public sealed partial class SceneAssets

{

    private AuthoredRouteData? originalRouteTrack93;
    public AuthoredRouteData? AuthoredRoute { get=>NativeCompletion93?.Geometry.Source??UserTrackInput93?.CurrentRoute??originalRouteTrack93; init=>originalRouteTrack93=value; }
    private AuthoredTerrainData? originalAuthoredTerrainHeight93;
    public AuthoredTerrainData? AuthoredTerrain { get=>NativeCompletion93?.Terrain??UserTrackInput93?.CurrentTerrain??UserTerrainHeight93?.NativeTerrain??originalAuthoredTerrainHeight93; init=>originalAuthoredTerrainHeight93=value; }
    public SourceBridgeSpecifications? SourceBridgeSpecifications { get; init; }

    private NativeVehicleInitialInputSidecar? _nativeVehicleInitialInputs;

    public NativeVehicleInitialInputSidecar? NativeVehicleInitialInputs { get=>_nativeVehicleInitialInputs; init=>_nativeVehicleInitialInputs=value; }

    public WaterData? Water { get=>_water97f1??_waterInit97f1; init=>_waterInit97f1=value; }
    private WaterData? _waterInit97f1;

    private Dictionary<uint,int[]> originalSourceLinkPaths93=new();
    public Dictionary<uint,int[]> SourceLinkPaths { get=>NativeCompletion93?.SourceLinkPaths??originalSourceLinkPaths93; init=>originalSourceLinkPaths93=value; }
    public required string MapId { get; init; }

    /// <summary>Round 55: absolute assets dir, so the scene can load generated

    /// side files (crossing_data.json) from the active map.</summary>

    public string AssetsDir { get; init; } = "";

    public required string MapName { get; init; }

    private TerrainData originalTerrainHeight93=null!;
    private TrackData originalTrackHeight93=null!;
    public required TerrainData Terrain { get=>UserTerrainHeight93?.Surface?.Terrain??originalTerrainHeight93; init=>originalTerrainHeight93=value; }
    public required TrackData Track { get=>NativeCompletion93?.Rail.Track??userTrackProjection93??userHeightTrack93??originalTrackHeight93; init=>originalTrackHeight93=value; }
    private TrackData? originalRoads93,originalFences93,originalWires93,originalTrees93;
    public TrackData? Roads { get=>NativeCompletion93?.Graphs["road"].Track??originalRoads93; init=>originalRoads93=value; }
    public TrackData? Fences { get=>NativeCompletion93?.Graphs["fence"].Track??originalFences93; init=>originalFences93=value; }
    public TrackData? Wires { get=>NativeCompletion93?.Graphs["wire"].Track??originalWires93; init=>originalWires93=value; }
    public TrackData? Trees { get=>NativeCompletion93?.Graphs["trees"].Track??originalTrees93; init=>originalTrees93=value; }
    private TrackData? originalOtherTrack98;
    public TrackData? Other { get => originalOtherTrack98; init => originalOtherTrack98 = value; }

    public List<SplineStyleRun> OtherStyles { get; init; } = new();

    /// <summary>HLST v1 style runs paired with the spline files above.</summary>

    private List<SplineStyleRun> originalTrackStyles93=null!,originalRoadStyles93=null!,originalFenceStyles93=null!,originalWireStyles93=null!,originalTreeStyles93=null!;
    public required List<SplineStyleRun> TrackStyles { get=>NativeCompletion93?.Styles["rail"]??originalTrackStyles93; init=>originalTrackStyles93=value; }
    public required List<SplineStyleRun> RoadStyles { get=>NativeCompletion93?.Styles["road"]??originalRoadStyles93; init=>originalRoadStyles93=value; }
    public required List<SplineStyleRun> FenceStyles { get=>NativeCompletion93?.Styles["fence"]??originalFenceStyles93; init=>originalFenceStyles93=value; }
    public required List<SplineStyleRun> WireStyles { get=>NativeCompletion93?.Styles["wire"]??originalWireStyles93; init=>originalWireStyles93=value; }
    public required List<SplineStyleRun> TreeStyles { get=>NativeCompletion93?.Styles["trees"]??originalTreeStyles93; init=>originalTreeStyles93=value; }
    /// <summary>Route-reviewed style links that visually and operationally

    /// continue the railway despite a non-rail source KUID (legacy

    /// vertex-keyed form; report 42 moved new corrections to

    /// <see cref="LinkVerdicts"/> keyed by raw mapfile.trk handle).</summary>

    public List<RailLinkOverride> RailLinkOverrides { get; init; } = new();

    /// <summary>report 42: raw mapfile.trk link records (link_handles.json),

    /// keyed by the stable handle value; bind route verdicts without relying

    /// on TLTR vertex offsets.</summary>

    private List<LinkHandle> originalTrackLinks93=new();
    public List<LinkHandle> LinkHandles { get=>NativeCompletion93?.LinkHandles??userTrackLinks93??originalTrackLinks93; init=>originalTrackLinks93=value; }
    /// <summary>Native Rails layout guide span starts with validated carried tSkt

    /// links. The carried links own both their visible and physical rails.</summary>

    private HashSet<int> originalRailGuideSpanStarts93=new();
    private readonly HashSet<int> nativeNoLegacyGuideVertices93=new();
    public HashSet<int> RailGuideSpanStarts { get=>NativeCompletion93 is null?originalRailGuideSpanStarts93:nativeNoLegacyGuideVertices93; init=>originalRailGuideSpanStarts93=value; }
    /// <summary>report 42: explicit per-raw-handle route decisions. Every

    /// non-rail link drawn/driven as rail on this route must have a "rail"

    /// verdict; "keep" blocks the automatic connector rule.</summary>

    public List<LinkVerdict> LinkVerdicts { get; init; } = new();

    /// <summary>report 42: true when the route replaces the automatic 16 m

    /// connector rule with explicit linkVerdicts (British Midlands). The

    /// automatic rule then only detects unreviewed candidates, which stay

    /// non-drivable and are logged for the ledger.</summary>

    public bool ExplicitConnectorPolicy { get; init; }

    /// <summary>Native record IDs and styles were validated by the exporter.

    /// Preserve authored spline placements instead of masking class mistakes.</summary>

    public bool NativeSplineIdentities { get; init; }
    internal bool SourceRailTopology98 { get; init; }

    /// <summary>Primary bridges (bridges2.bin TLB2 v1, struct21: 15 spans).</summary>

    private List<BridgeSpan2> originalBridges2_93=null!;
    private readonly List<BridgeSpan2> nativeNoLegacyBridges2_93=new();
    public required List<BridgeSpan2> Bridges2 { get=>NativeCompletion93 is null?originalBridges2_93:nativeNoLegacyBridges2_93; init=>originalBridges2_93=value; }
    /// <summary>Legacy bridges.bin TLBR v1 (32 spans) kept as fallback for

    /// spans bridges2 does not cover (report 19 Â§5 unresolved rBkt records).</summary>

    private List<BridgeSpan> originalLegacyBridges93=null!;
    private readonly List<BridgeSpan> nativeNoLegacyBridges93=new();
    public required List<BridgeSpan> LegacyBridges { get=>NativeCompletion93 is null?originalLegacyBridges93:nativeNoLegacyBridges93; init=>originalLegacyBridges93=value; }
    /// <summary>catalog/spline_assets.json: kuid -> mesh/texture/segment info.</summary>

    public required Dictionary<string, SplineAssetInfo> SplineAssets { get; init; }

    public GroundData? Ground { get=>_ground97f1??_groundInit97f1; init=>_groundInit97f1=value; }
    private GroundData? _groundInit97f1;

    public required TrackMaterialIds TrackMaterials { get; init; }

    public StructureMaterialIds? Structures { get; init; }

    public required List<PortalPlacement> Portals { get; init; }

    public required List<MeshData> Meshes { get; init; }

    /// <summary>CAB-CATALOGUE: imported original interiors (one per asset) plus

    /// the per-traincar interior binding, or null when the catalog has no cab

    /// manifest.</summary>

    public CabCatalogueSet? Cabs { get; init; }

    private List<SceneryPlacementData> originalPlacements93=null!;
    public required List<SceneryPlacementData> Placements { get=>NativeRemainingPlan93?.Placements??NativeCompletion93?.Placements??originalPlacements93; init=>originalPlacements93=value; }
    private List<ConsistInfo> _consists = new();

    public required List<ConsistInfo> Consists { get=>_consists; init=>_consists=value; }

    public required List<MaterialData> Materials { get; init; }

    public required Dictionary<string, TextureImage> Textures { get; init; }

    private AssetCounts _counts = new();

    public required AssetCounts Counts { get=>_counts; init=>_counts=value; }

}



public sealed class RailLinkOverride

{

    public required string Class { get; init; }

    public required string Kuid { get; init; }

    public required int VertexStart { get; init; }

    public required int VertexCount { get; init; }

    public required float[] StartXz { get; init; }

    public required float[] EndXz { get; init; }

}



/// <summary>report 42: one raw mapfile.trk TrackStretch/TrackBridge record

/// bound to its live knot pair (link_handles.json TLK1). Endpoints are GL

/// (x, height, z=-north), the same frame as the TLTR bins.</summary>

public sealed class LinkHandle

{

    public required uint Handle { get; init; }

    public required string Kind { get; init; }

    public required string Class { get; init; }

    public required string Kuid { get; init; }

    public required int KnotA { get; init; }

    public required int KnotB { get; init; }

    public required float[] A { get; init; }

    public required float[] B { get; init; }

    public float LengthM { get; init; }

    internal bool IsCollapsedRailConnector98 { get; init; }

}



/// <summary>report 42: an explicit, auditable route decision for one raw

/// handle. "rail" forces the link into the drivable union and draws the rail

/// style across it; "keep" blocks it from every connector path.</summary>

public sealed class LinkVerdict

{

    public required uint Handle { get; init; }

    public required string Class { get; init; }

    public required string Kuid { get; init; }

    public required float[] EndA { get; init; }

    public required float[] EndB { get; init; }

    /// <summary>"rail" or "keep" (case-insensitive).</summary>

    public required string Verdict { get; init; }

    public string Reason { get; init; } = "";

    public string Evidence { get; init; } = "";

}

