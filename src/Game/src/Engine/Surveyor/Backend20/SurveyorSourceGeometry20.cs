#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.Backend20;

public sealed record SurveyorSourceMesh20(uint? Handle,int Material,float[] Vertices,uint[] Indices)
{
    internal Mesh? Packed97f11 { get; init; }
    internal float[]? Tangents98 { get; init; }
    internal int IndexCount97f11 => Packed97f11?.IndexCount ?? Indices.Length;

    internal SurveyorSourceMesh20 Pack97f11()
        => Indices.Length == 0 ? this : new(Handle, Material, [], [])
        {
            Packed97f11 = Mesh.CreateDeferredSplineSurface98(Vertices, Indices, Tangents98),
        };

    public static IReadOnlyList<SurveyorSourceMesh20> FromProduction(uint? handle,SceneAssets actual,IReadOnlyList<BentSplineMesh> bent,IReadOnlyList<SplinePlacement> instances)
    {
        var result=bent.Select(m=>new SurveyorSourceMesh20(handle,m.MaterialId,(float[])m.Vertices.Clone(),(uint[])m.Indices.Clone())
            { Tangents98 = m.Tangents98 is { } tangents ? (float[])tangents.Clone() : null }).ToList();
        foreach(var instance in instances)
        {
            if(instance.MeshId<0||instance.MeshId>=actual.Meshes.Count)throw new InvalidDataException("Production spline instance has no actual catalog mesh.");
            var mesh=actual.Meshes[instance.MeshId];float[] vertices=(float[])mesh.Vertices.Clone();
            for(int p=0;p<vertices.Length;p+=8)
            {
                var position=Vector3.TransformPosition(new(vertices[p],vertices[p+1],vertices[p+2]),instance.Model);
                var normal=Vector3.TransformNormal(new(vertices[p+3],vertices[p+4],vertices[p+5]),instance.Model);
                if(normal.LengthSquared>0)normal.Normalize();vertices[p]=position.X;vertices[p+1]=position.Y;vertices[p+2]=position.Z;vertices[p+3]=normal.X;vertices[p+4]=normal.Y;vertices[p+5]=normal.Z;
            }
            result.Add(new(handle,mesh.MaterialId,vertices,(uint[])mesh.Indices.Clone()));
        }
        foreach(var mesh in result)
            if(mesh.Material<0||mesh.Material>=actual.Materials.Count||mesh.Vertices.Length%8!=0||mesh.Indices.Length%3!=0||mesh.Indices.Any(i=>i>=mesh.Vertices.Length/8)||mesh.Vertices.Any(v=>!float.IsFinite(v)))throw new InvalidDataException("Invalid actual production source mesh.");
        return result;
    }
}
public sealed record SurveyorSourcePacket20(string TrkSha256,string GndSha256,string TerrainSha256,
    IReadOnlyDictionary<uint,SurveyorNativeCoordinate> Points,IReadOnlyDictionary<uint,AuthoredRouteLink> Links,
    IReadOnlyDictionary<uint,uint[]> CurveWords,IReadOnlyDictionary<uint,NativeCellBounds> Bounds,
    IReadOnlyList<SurveyorSourceMesh20> Meshes,IReadOnlySet<uint> ExternallyRendered,IReadOnlyDictionary<uint,uint[]> CarriedRenderOwners,
    AuthoredRouteData? Source,NativeSourceProjection? Projection,IReadOnlyDictionary<uint,NativePortCurveState> NativeCurves)
{
    // Set only by the graph transaction after exact link and knot-membership comparison.
    internal string? SameLinkRowsBeforeMove98 { get; set; }
    internal SurveyorHighlandEndpointMove98[]? HighlandEndpoints98 { get; init; }
    internal IReadOnlyDictionary<uint, ExternalSplineLodModule98[]>? ExternalLodModules98 { get; init; }

    internal bool HasSeparateMesh98(uint handle) =>
        ExternallyRendered.Contains(handle) || ExternalLodModules98?.ContainsKey(handle) == true;

    internal bool MatchesHighlandEndpoints98(SurveyorHighlandEndpointMove98[]? edits) =>
        ReferenceEquals(HighlandEndpoints98, edits) ||
        (HighlandEndpoints98 is not null && edits is not null && HighlandEndpoints98.AsSpan().SequenceEqual(edits));

    internal bool HasPointLink97f11(uint handle) => Links[handle].Kind == "tSkt" &&
        NativeCurves.TryGetValue(handle, out var curve) && curve.Curve?.Length == 0 && curve.TraversalLength == 0;
}

/// <summary>Concrete source finalizer over current TRK/GND and actual retained
/// resource catalogs. Reconstructs ALL native controls, branch/preferred choices,
/// bridge projection owners and render meshes before an edit commits. No supplied
/// coefficients, substitute mesh, Forward0 or success callback is admitted.</summary>
public sealed partial class SurveyorSourceGeometry20
{
    private readonly SceneAssets _actual;
    private IReadOnlyList<NativeRouteResourceAcquisition.SceneOwner>? _sceneOwners98;
    private readonly HashSet<uint> _external;

    internal void BindFreshCompoundShapes98(IReadOnlyList<NativeRouteResourceAcquisition.SceneOwner> owners)
    {
        if (owners.Count == 0) return;
        if (_sceneOwners98 is not null)
            throw new InvalidOperationException("Fresh compound shapes must bind before curve acquisition.");
        _sceneOwners98 = NativeRouteResourceAcquisition.ReadSceneOwners(_actual).Concat(owners).ToArray();
    }

    private NativeRouteResourceAcquisitionReport AcquireSceneOwners98(NativeRouteResourceOwner resources)
    {
        // These rows describe the installed scene supplied to this edit owner.
        // The live acquisitions below still verify the current handles,
        // placements and mesh readiness on every build.
        _sceneOwners98 ??= NativeRouteResourceAcquisition.ReadSceneOwners(_actual);
        return NativeRouteResourceAcquisition.InitializeSurveyorOwners98(resources, _actual,
            EditorCompoundOwners98(resources, _sceneOwners98));
    }
    private readonly HashSet<uint> _preferred=new();
    private SurveyorNativeGround _ground;
    private TerrainData _terrain;
    private string? _nativeGroundSha98;
    private byte[]? _nativeTerrainWire98;
    private AuthoredTerrainData? _nativeTerrain98;

    private string NativeGroundSha98 => _nativeGroundSha98 ??= NativeBytes.Hash(_ground.Encode());

    private void InvalidateNativeTerrain98()
    {
        _nativeGroundSha98 = null;
        _nativeTerrainWire98 = null;
        _nativeTerrain98 = null;
    }
    private sealed record ChunkyMeshReuse28(uint[] CurveWords,SourceChunkyTrackProfile Profile,
        bool PreservesCurve,uint[] SampledSectors,MeshProof98 MeshProof,IReadOnlyList<SurveyorSourceMesh20> Meshes)
    {
        internal bool SameInput(uint[] words,SourceChunkyTrackProfile profile,bool preserve)
            => preserve==PreservesCurve && words.AsSpan().SequenceEqual(CurveWords) &&
                BitConverter.SingleToUInt32Bits(profile.Period)==BitConverter.SingleToUInt32Bits(Profile.Period) &&
                profile.RailMaterialId==Profile.RailMaterialId && profile.BallastMaterialId==Profile.BallastMaterialId &&
                profile.BallastNormal98 == Profile.BallastNormal98 &&
                MemoryMarshal.AsBytes(profile.Profile.AsSpan()).SequenceEqual(MemoryMarshal.AsBytes(Profile.Profile.AsSpan()));
    }
    private Dictionary<uint,ChunkyMeshReuse28> _chunkyMeshes28=new();
    private Dictionary<uint,NativeTerrainBoard?> _chunkyBoards98=new();
    private (string Track,IReadOnlyList<SurveyorSourceMesh20> Meshes)? _lastMeshCollection98;
    private sealed record PlainMesh97f11(SplineAssetInfo Asset, List<Vector3> Path, bool PreservesCurve,
        NativeRailCurve Curve, uint Sector, IReadOnlyDictionary<uint, AuthoredTerrainGrid> NativeGrids,
        bool Bridge, bool RoadDeck, MeshProof98 Proof, IReadOnlyList<SurveyorSourceMesh20> Meshes,
        SectionInfo[]? SampledSections, bool CapStart98 = true, bool CapEnd98 = true);
    private readonly record struct PlainSplineEmission98(AuthoredRouteLink Link, SplineAssetInfo Asset,
        List<Vector3> Path, NativeRailCurve Curve, uint Sector, bool PreservesCurve, bool Bridge,
        bool RoadDeck, bool Memoize, bool ObserveSections, bool CapStart98 = true, bool CapEnd98 = true);
    private readonly record struct PlainSplineOutput98(IReadOnlyList<SurveyorSourceMesh20> Meshes,
        MeshProof98? Proof, SectionInfo[]? SampledSections);

    private IReadOnlyDictionary<uint, NativePortCurveState>? _previousCurveSamples98;
    private Dictionary<uint,PlainMesh97f11> _plainMeshes97f11 = new();
    private TerrainData? _plainTerrain98;
    private bool _plainIndicesAreLocal98;

    private static bool SamePlainTerrainLayout98(TerrainData previous,TerrainData current)
    {
        if (previous.Sections.Count != current.Sections.Count || previous.Vertices.Length != current.Vertices.Length ||
            current.Vertices.Length%TerrainData.VertexStrideFloats!=0 ||
            !previous.Indices.AsSpan().SequenceEqual(current.Indices)) return false;
        for (int i=0;i<previous.Sections.Count;i++)
        {
            var a=previous.Sections[i];var b=current.Sections[i];
            if (a.H!=b.H || a.V!=b.V || a.VertexStart!=b.VertexStart || a.VertexCount!=b.VertexCount ||
                a.IndexStart!=b.IndexStart || BitConverter.SingleToUInt32Bits(a.WorldX)!=BitConverter.SingleToUInt32Bits(b.WorldX) ||
                BitConverter.SingleToUInt32Bits(a.WorldY)!=BitConverter.SingleToUInt32Bits(b.WorldY)) return false;
        }
        var left=MemoryMarshal.Cast<float,uint>(previous.Vertices.AsSpan());
        var right=MemoryMarshal.Cast<float,uint>(current.Vertices.AsSpan());
        for (int p=0;p<left.Length;p+=TerrainData.VertexStrideFloats)
            if (left[p]!=right[p] || left[p+2]!=right[p+2]) return false;
        return true;
    }

    private static bool PlainTerrainIndicesAreLocal98(TerrainData terrain)
    {
        // Both emitters skip sections outside the classic layout. For a
        // candidate it must be sufficient to track just that section's heights.
        const int indexCount=72*72*6;
        foreach (var section in terrain.Sections)
        {
            if (section.VertexCount!=73*73) continue;
            if (section.VertexStart<0 || section.VertexStart>terrain.VertexCount-section.VertexCount ||
                section.IndexStart<0 || section.IndexStart>terrain.Indices.Length-indexCount) return false;
            uint start=(uint)section.VertexStart,end=start+(uint)section.VertexCount;
            foreach (uint index in terrain.Indices.AsSpan(section.IndexStart,indexCount))
                if (index<start || index>=end) return false;
        }
        return true;
    }

    private static bool SamePlainTerrainHeights98(TerrainData previous,TerrainData current,SectionInfo section)
    {
        var left=MemoryMarshal.Cast<float,uint>(previous.Vertices.AsSpan());
        var right=MemoryMarshal.Cast<float,uint>(current.Vertices.AsSpan());
        int first=section.VertexStart*TerrainData.VertexStrideFloats+1;
        int end=first+section.VertexCount*TerrainData.VertexStrideFloats;
        for (int p=first;p<end;p+=TerrainData.VertexStrideFloats)
            if (left[p]!=right[p]) return false;
        return true;
    }
    private static bool SamePath97f11(List<Vector3> a, List<Vector3> b)
        => System.Runtime.InteropServices.MemoryMarshal.AsBytes(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(a))
            .SequenceEqual(System.Runtime.InteropServices.MemoryMarshal.AsBytes(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(b)));
    private static int _packedHashComparisons98 =
        Environment.GetEnvironmentVariable("TRAINZLAB_TRACE_SURVEYOR_SPLINE98") == "1" ? 8 : 0;

    private sealed class MeshProof98
    {
        private const int DigestBytes = 32;
        private const int RowBytes = sizeof(int) + DigestBytes;
        private readonly byte[]? _packed;
        private readonly string? _rawDigest;

        internal MeshProof98(IReadOnlyList<SurveyorSourceMesh20> meshes)
        {
            if (meshes.Count > 128 || meshes.Any(mesh => mesh.Packed97f11 is null))
            {
                _rawDigest = MeshHash28(meshes);
                return;
            }
            _packed = new byte[meshes.Count * RowBytes];
            for (int i = 0; i < meshes.Count; i++)
            {
                var mesh = meshes[i];
                var row = _packed.AsSpan(i * RowBytes,RowBytes);
                BitConverter.TryWriteBytes(row,mesh.Material);
                mesh.Packed97f11!.DeferredGeometryDigest97f11().AsSpan().CopyTo(row[sizeof(int)..]);
            }
        }

        internal bool Matches(IReadOnlyList<SurveyorSourceMesh20> meshes)
        {
            if (_packed is null) return _rawDigest == MeshHash28(meshes);
            if (meshes.Count != _packed.Length / RowBytes) return false;
            for (int i = 0; i < meshes.Count; i++)
            {
                var mesh = meshes[i];
                var row = _packed.AsSpan(i * RowBytes,RowBytes);
                if (mesh.Packed97f11 is not { } packed ||
                    mesh.Material != BitConverter.ToInt32(row) ||
                    !row[sizeof(int)..].SequenceEqual(packed.DeferredGeometryDigest97f11()))
                    return false;
            }
            return true;
        }
    }

    private static string MeshHash28(IReadOnlyList<SurveyorSourceMesh20> meshes)
    {
        const int maxPackedMeshes = 128;
        const int digestBytes = 32;
        const int entryBytes = sizeof(int) + digestBytes;
        if (meshes.Count > maxPackedMeshes) return MeshHashIncremental98(meshes);

        Span<byte> bytes = stackalloc byte[meshes.Count * entryBytes];
        for (int index = 0; index < meshes.Count; index++)
        {
            var mesh = meshes[index];
            if (mesh.Packed97f11 is not { } packed) return MeshHashIncremental98(meshes);
            // Read the live backing on every check. A disposed mesh still
            // throws through the same accessor as the incremental reader.
            byte[] digest = packed.DeferredGeometryDigest97f11();
            if (digest.Length != digestBytes) return MeshHashIncremental98(meshes);
            Span<byte> entry = bytes.Slice(index * entryBytes, entryBytes);
            BitConverter.TryWriteBytes(entry, mesh.Material);
            digest.AsSpan().CopyTo(entry[sizeof(int)..]);
        }

        Span<byte> combined = stackalloc byte[digestBytes];
        SHA256.HashData(bytes, combined);
        string result = Convert.ToHexString(combined).ToLowerInvariant();
        if (_packedHashComparisons98 > 0 &&
            System.Threading.Interlocked.Decrement(ref _packedHashComparisons98) >= 0 &&
            result != MeshHashIncremental98(meshes))
            throw new InvalidDataException("Packed editor spline fingerprint differs from the incremental readback.");
        return result;
    }

    private static string MeshHashIncremental98(IReadOnlyList<SurveyorSourceMesh20> meshes)
    {
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var mesh in meshes)
        {
            hash.AppendData(BitConverter.GetBytes(mesh.Material));
            if (mesh.Packed97f11 is { } packed) hash.AppendData(packed.DeferredGeometryDigest97f11());
            else
            {
                RoutePreparation926.AppendGeometryBytes(hash, MemoryMarshal.AsBytes(mesh.Vertices.AsSpan()));
                RoutePreparation926.AppendGeometryBytes(hash, MemoryMarshal.AsBytes(mesh.Indices.AsSpan()));
                if (mesh.Tangents98 is { } tangents)
                    RoutePreparation926.AppendGeometryBytes(hash, MemoryMarshal.AsBytes(tangents.AsSpan()));
            }
        }
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }
    public SurveyorSourceGeometry20(SceneAssets actual,SurveyorNativeGround currentGround,TerrainData currentTerrain,IReadOnlySet<uint> actualExternallyRendered)
    {
        ValidateTerrain20(currentGround,currentTerrain);_actual=actual;_ground=new(currentGround.Encode());_terrain=currentTerrain;_external=actualExternallyRendered.ToHashSet();
        if(!actual.NativeSplineIdentities||actual.AuthoredRoute is null)throw new InvalidDataException("Actual original source/canonical spline catalog required.");
        // The installed plan is the same input that creates Scene's live PBR
        // owner. Its saved layout/caps are not ordinary spline mesh modules.
        if (actual.HighlandProceduralTrack98 is not null)
            _external.Add(HighlandProceduralTrackPlan98.Handle);
        if(actual.AuthoredRoute.Links.Values.Any(l=>l.Kind=="rBkt"))_= NativeCompletionBindings93.BridgeInputs(actual,actual.SourceBridgeSpecifications??throw new InvalidDataException("Original bridge specification registry is missing."));
    }
    public void SetGround20(SurveyorNativeGround current,TerrainData actualCurrentTerrain)
    {
        ValidateTerrain20(current,actualCurrentTerrain);
        _lastBuildPacket98 = null;
        _ground=new(current.Encode());
        InvalidateNativeTerrain98();
        if (ReferenceEquals(_plainTerrain98,actualCurrentTerrain))
        {
            // Explicitly rebinding the same storage provides no old height snapshot.
            _plainTerrain98=null;
            _plainMeshes97f11.Clear();
        }
        _terrain=actualCurrentTerrain;
    }
    internal SurveyorSourcePacket20? RebindSameHeights98(SurveyorNativeGround ground,TerrainData terrain,
        SurveyorSourcePacket20 previous)
    {
        if (!_ground.HasSameGroundHeights98(ground)) return null;
        string terrainHash=TrainzLab.Engine.Surveyor.TerrainIntegration.SurveyorTerrainSurface.TerrainHash(terrain);
        if (terrainHash!=previous.TerrainSha256) return null;
        ValidateTerrain20(ground,terrain);
        _lastBuildPacket98 = null;
        _ground=ground;
        _terrain=terrain;
        InvalidateNativeTerrain98();
        return previous with { GndSha256=NativeGroundSha98 };
    }

    private static void ValidateTerrain20(SurveyorNativeGround current,TerrainData actualTerrain)
    {
        if(!current.Sections.Select(s=>(s.X,s.Y)).ToHashSet().SetEquals(actualTerrain.Sections.Select(s=>(s.H,s.V))))throw new InvalidDataException("Current GND boards do not have the actual loaded terrain source population.");
    }
    public void SetPreferred20(IReadOnlySet<uint> actualPreferred){_preferred.Clear();_preferred.UnionWith(actualPreferred);}
    internal bool IsPreferredBridgePeer98(uint handle) => _preferred.Contains(handle);
    internal AuthoredTerrainData TrainPreviewTerrain98(SurveyorSourcePacket20 packet)
    {
        if (packet.GndSha256 != NativeGroundSha98)
            throw new InvalidDataException("Train preview terrain belongs to a different GND generation.");
        return NativeTerrain(packet.TrkSha256);
    }

    private AuthoredTerrainData NativeTerrain(string routeHash)
    {
        if (_nativeTerrain98 is { } decoded && _nativeTerrainWire98 is { } wire)
        {
            if (decoded.RouteSha256 == routeHash) return decoded;
            // The private NTH1 wire image has immutable heights. An edit to
            // track changes exactly bytes 40 through 71, its source TRK SHA.
            Convert.FromHexString(routeHash).CopyTo(wire, 40);
            return _nativeTerrain98 = decoded.WithEditorRoute98(NativeBytes.Hash(wire), routeHash);
        }

        using var output = new MemoryStream();
        using (var writer = new BinaryWriter(output, System.Text.Encoding.UTF8, true))
        {
            writer.Write("NTH1"u8);
            writer.Write(1u);
            writer.Write(Convert.FromHexString(NativeGroundSha98));
            writer.Write(Convert.FromHexString(routeHash));
            writer.Write((uint)_ground.Sections.Count);
            foreach (var board in _ground.Sections)
            {
                writer.Write((uint)(ushort)board.X | ((uint)(ushort)board.Y << 16));
                for (int y = 0; y < 76; y++)
                    for (int x = 0; x < 76; x++) writer.Write(_ground.HeightBitsAt97f11(board.X, board.Y, x, y));
            }
        }
        byte[] raw = output.ToArray();
        _nativeTerrain98 = AuthoredTerrainData.Read(raw, NativeBytes.Hash(raw), NativeGroundSha98, routeHash);
        _nativeTerrainWire98 = raw;
        return _nativeTerrain98;
    }
    // CreatePoint only appends an unattached v3 knot. Preserve the existing
    // native curves, projection boards and triangles with a new TRK identity.
    internal SurveyorSourcePacket20 AppendDetachedKnot97f11(byte[] actualTrk,
        SurveyorSourcePacket20 previous, uint point)
    {
        string hash = NativeBytes.Hash(actualTrk);
        var source = AuthoredRouteData.Read(actualTrk, hash);
        if (previous.Projection is null || !source.Knots.TryGetValue(point, out var newKnot) ||
            newKnot.Handles.Any(handle => handle != uint.MaxValue) || previous.Points.ContainsKey(point) ||
            source.Knots.Count != previous.Points.Count + 1 || source.Links.Count != previous.Links.Count)
            throw new InvalidDataException("Detached knot fast path received a connected or foreign edit.");
        var knots = new Dictionary<uint, SurveyorNativeCoordinate>(previous.Points)
        {
            [point] = new SurveyorNativeTrack(actualTrk).ReadKnot(point).Position
        };
        return previous with { TrkSha256 = hash, Points = knots, Links = source.Links, Source = source,
            Projection = previous.Projection.WithDetachedKnot97f11(point) };
    }

    internal bool CanReuse97f11(byte[] track, SurveyorSourcePacket20 packet)
        => ReuseMismatch98(track, packet) is null;

    internal string? ReuseMismatch98(byte[] track, SurveyorSourcePacket20 packet)
    {
        if (packet.HighlandEndpoints98 is not null) return "Highland endpoint authoring";
        if (_preferred.Count != 0) return "preferred spline owners";
        if (!_external.SetEquals(packet.ExternallyRendered)) return "external render owners";
        if (packet.GndSha256 != NativeGroundSha98) return "native ground digest";
        if (packet.TerrainSha256 != TrainzLab.Engine.Surveyor.TerrainIntegration.SurveyorTerrainSurface.TerrainHash(_terrain))
            return "terrain surface digest";
        return packet.TrkSha256 == NativeBytes.Hash(track) ? null : "composed native track digest";
    }


    internal NativeSourceProjection BuildSplitKnotProjection98(AuthoredRouteData source)
    {
        var terrain = NativeTerrain(source.Sha256);
        return new(source, terrain, ReadNativeBridgeOwners98(source), terrain.Grids.Keys.ToHashSet());
    }

    internal void InspectBridgeCurves98(byte[] trk, Action<AuthoredRouteData,NativePortCurveCatalog> fit,
        bool snapshotResources = false)
    {
        var source=AuthoredRouteData.Read(trk,NativeBytes.Hash(trk));
        var resources=new NativeRouteResourceOwner(source);
        var bridges=ReadNativeBridgeOwners98(source);
        try
        {
            var initialized=AcquireSceneOwners98(resources);
            if(!initialized.Complete)throw new InvalidDataException("The bridge fit has no native resource owner.");
            fit(source,NativePortCatalogue98(source,trk,resources,bridges,snapshotResources:snapshotResources));
        }
        finally
        {
            foreach(uint id in source.Links.Keys)
            {
                var entry=resources[id];
                if(entry.Initialized)entry.Remove(entry.Asset,null);
            }
        }
    }

    private Dictionary<uint,NativeSourceBridgeProjection> ReadNativeBridgeOwners98(AuthoredRouteData source)
    {
        var bridges=new Dictionary<uint,NativeSourceBridgeProjection>();
        foreach(var link in source.Links.Values.Where(link=>link.Kind=="rBkt"))
        {
            if(_actual.SourceBridgeSpecifications is not { } specs||!specs.Specifications.TryGetValue(link.Kuid,out var spec)||spec.Kind!="bridge")
                throw new InvalidDataException("Current composite has no original BridgeSpec: "+link.Kuid);
            bridges.Add(link.Id,new(spec.Height,true));
        }
        return bridges;
    }

    private static Dictionary<uint,NativeBridgePortOwner> NativeBridgePorts98(AuthoredRouteData source,
        IReadOnlyDictionary<uint,NativeSourceBridgeProjection> bridges)
        => source.Links.Values.ToDictionary(link=>link.Id,link=>new NativeBridgePortOwner(
            link.Kind=="rBkt"?bridges[link.Id].Height:null,
            source.CompositeParents.TryGetValue(link.Id,out uint parent)?bridges[parent].Height:null));

    private NativePortCurveCatalog NativePortCatalogue98(AuthoredRouteData source,byte[] trk,
        NativeRouteResourceOwner resources,IReadOnlyDictionary<uint,NativeSourceBridgeProjection> bridges,
        IReadOnlyDictionary<uint,sbyte>? branches=null,IReadOnlyDictionary<uint,NativeBridgePortOwner>? owners=null,
        bool snapshotResources=false)
    {
        owners ??= NativeBridgePorts98(source,bridges);
        branches ??= NativeRouteJunctionOwner.ReadInitialBranches(source,trk);
        var links=source.Links.ToDictionary(row=>row.Key,
            row=>new NativePortLink(row.Key,row.Value.Start,row.Value.End,resources.Snapshot(row.Key)));
        var knots=source.Knots.ToDictionary(row=>row.Key,row=>row.Value with { SelectedBranch=branches[row.Key] });
        if(_preferred.Any(id=>!source.Links.ContainsKey(id)))throw new InvalidDataException("Foreign preferred track handle.");
        var catalog = new NativePortCurveCatalog(links,knots,owners,_preferred,snapshotResources?null:resources);
        if (source.HighlandCurves98 is { } authoredCurves) catalog.BindHighlandCurves98(authoredCurves);
        return catalog;
    }

    public SurveyorSourcePacket20 Build(byte[] actualTrk) => Build(actualTrk, bindEmptyGraph: false);

    internal SurveyorSourcePacket20 BuildHighlandEndpoints98(byte[] actualTrk, SurveyorHighlandEndpointMove98[]? edits,
        string terrainHash) => Build(actualTrk, bindEmptyGraph: false, unchangedTerrainSha256: terrainHash, highlandEndpoints: edits);
    internal SurveyorSourcePacket20 BuildRuntime98(byte[] actualTrk) => Build(actualTrk, bindEmptyGraph: true);

    internal SurveyorSourcePacket20 BuildDriverWithEditorMeshes98(byte[] actualTrk,SurveyorSourcePacket20 editor)
        => Build(actualTrk,bindEmptyGraph:true,driverMeshBasis:editor);

    internal SurveyorSourcePacket20 BuildHeldSpline98(byte[] actualTrk, SurveyorSourcePacket20 previous)
    {
        // A held knot edit leaves the terrain owner untouched. Only the
        // track digest changes; TerrainData is rebound on a ground edit.
        if (!ReferenceEquals(previous, _lastBuildPacket98) || previous.GndSha256 != NativeGroundSha98)
            return Build(actualTrk);
        return Build(actualTrk, bindEmptyGraph: false, previous.TerrainSha256);
    }

    private sealed record HeldKnotBasis98(byte[] Track,TerrainData Terrain,AuthoredTerrainData NativeTerrain,
        IReadOnlyDictionary<uint,SurveyorNativeKuid> Assets,IReadOnlyDictionary<uint,sbyte> Branches,
        IReadOnlyDictionary<uint,NativeSourceBridgeProjection> Bridges,IReadOnlyDictionary<uint,NativeBridgePortOwner> BridgePorts);
    private sealed record HeldKnotCoordinate98(SurveyorSourcePacket20 Previous,HeldKnotBasis98 Basis,
        uint Knot,SurveyorNativeCoordinate Position);
    private HeldKnotBasis98? _heldKnotBasis98;
    internal int HeldKnotMetadataReuses98 { get; private set; }

    internal SurveyorSourcePacket20 BuildHeldKnotCoordinate98(byte[] before,byte[] after,
        SurveyorSourcePacket20 previous,uint knot,int coordinateOffset)
    {
        const int coordinateLength=16;
        if(_heldKnotBasis98 is not { } basis || !ReferenceEquals(before,basis.Track) ||
            !ReferenceEquals(previous,_lastBuildPacket98) || !ReferenceEquals(_terrain,basis.Terrain) ||
            previous.GndSha256!=NativeGroundSha98 || previous.Source is not { } source || previous.Projection is null ||
            !source.Knots.ContainsKey(knot) || !previous.Points.TryGetValue(knot,out var previousPoint) ||
            before.Length!=after.Length || coordinateOffset<24 || coordinateOffset>before.Length-coordinateLength ||
            NativeBytes.U32(before,coordinateOffset-24)!=knot || NativeBytes.U32(before,coordinateOffset-20)!=0x746b5678 ||
            NativeBytes.U32(before,coordinateOffset-8)!=41 || NativeBytes.U32(before,coordinateOffset-4)!=3 ||
            SurveyorNativeCoordinate.Read(before,coordinateOffset)!=previousPoint ||
            !before.AsSpan(0,coordinateOffset).SequenceEqual(after.AsSpan(0,coordinateOffset)) ||
            !before.AsSpan(coordinateOffset+coordinateLength).SequenceEqual(after.AsSpan(coordinateOffset+coordinateLength)))
            return Build(after);

        var moved=SurveyorNativeCoordinate.Read(after,coordinateOffset);
        var result=Build(after,bindEmptyGraph:false,previous.TerrainSha256,new(previous,basis,knot,moved));
        HeldKnotMetadataReuses98++;
        return result;
    }

    private SurveyorSourcePacket20? _lastBuildPacket98;
    private SurveyorSourcePacket20 Build(byte[] actualTrk, bool bindEmptyGraph, string? unchangedTerrainSha256 = null,
        HeldKnotCoordinate98? heldKnot=null,SurveyorSourcePacket20? driverMeshBasis=null,
        SurveyorHighlandEndpointMove98[]? highlandEndpoints=null)
    {
        string hash=NativeBytes.Hash(actualTrk),gnd=NativeGroundSha98;
        string terrainHash = unchangedTerrainSha256 ??
            TrainzLab.Engine.Surveyor.TerrainIntegration.SurveyorTerrainSurface.TerrainHash(_terrain);
        Dictionary<uint,SurveyorNativeCoordinate> points;
        IReadOnlyDictionary<uint,SurveyorNativeKuid> assetsByHandle;
        AuthoredRouteData source;
        if (heldKnot is { } held)
        {
            var position=held.Position;
            uint sector=(uint)(ushort)position.SectorX|((uint)(ushort)position.SectorY<<16);
            points=new(held.Previous.Points) { [held.Knot]=position };
            source=held.Previous.Source!.WithSurveyorKnotCoordinate98(hash,held.Knot,
                new(sector,new(position.X,position.Y,position.Z)));
            assetsByHandle=held.Basis.Assets;
        }
        else if (actualTrk.AsSpan().StartsWith("HPT1"u8))
        {
            source = _actual.AuthoredRoute is { } original && original.Sha256 == hash ? original : AuthoredRouteData.Read(actualTrk,hash);
            (points, assetsByHandle)=source.ReadHighlandSurveyorTrack98(actualTrk);
            if (highlandEndpoints is { Length: > 0 })
            {
                source = source.WithHighlandEndpointMoves98(actualTrk, highlandEndpoints);
                foreach (var edit in highlandEndpoints)
                {
                    var point = source.Knots[edit.Knot].Point;
                    points[edit.Knot] = SurveyorNativeCoordinate.FromLocal((short)point.Sector, (short)(point.Sector >> 16),
                        point.Position.X, point.Position.Y, point.Position.Z);
                }
            }
        }
        else
        {
            if (highlandEndpoints is not null) throw new InvalidDataException("Highland endpoint edits require the original HPT1 bank.");
            var links=new SurveyorNativeRecords(actualTrk,0,2);var knots=new SurveyorNativeRecords(actualTrk,links.EndOffset);var native=new SurveyorNativeTrack(actualTrk);
            points=knots.Records.ToDictionary(r=>r.Id,r=>native.ReadKnot(r.Id).Position);
            if(links.Records.Count==0&&!bindEmptyGraph)
            {if(_external.Count!=0||_preferred.Count!=0)throw new InvalidDataException("An empty graph cannot retain external/preferred native handles.");_chunkyMeshes28.Clear();_chunkyBoards98.Clear();_lastMeshCollection98=null;_previousCurveSamples98=null;_plainTerrain98=null;_plainMeshes97f11.Clear();_heldKnotBasis98=null;return new(hash,gnd,terrainHash,points,new Dictionary<uint,AuthoredRouteLink>(),new Dictionary<uint,uint[]>(),new Dictionary<uint,NativeCellBounds>(),SplineBuilder.BuildSurveyorPortals20(_actual),new HashSet<uint>(),new Dictionary<uint,uint[]>(),null,null,new Dictionary<uint,NativePortCurveState>());}
            source=AuthoredRouteData.Read(actualTrk,hash);
            if(source.SerializedLinks98.Count!=links.Records.Count||source.Knots.Count!=knots.Records.Count)throw new NotSupportedException("An opaque original graph class cannot be discarded.");
            assetsByHandle=links.Records.ToDictionary(r=>r.Id,r=>r.Asset);
        }
        if (_actual.HighlandProceduralTrack98 is not null && source.Sha256 != _actual.AuthoredRoute!.Sha256)
            throw new InvalidDataException("Highland's procedural rail requires its authenticated authored layout.");
        var terrain=NativeTerrain(hash);var resources=new NativeRouteResourceOwner(source);
        var bridge=heldKnot?.Basis.Bridges??ReadNativeBridgeOwners98(source);
        try
        {
            var initialized=AcquireSceneOwners98(resources);if(!initialized.Complete)throw new InvalidDataException("Actual source resource acquisition is incomplete.");
            foreach (uint id in _external)
            {
                // Compound decks have a shape lease. The installed Highland
                // plan instead owns the authored curve and the rendered layout.
                bool procedural = id == HighlandProceduralTrackPlan98.Handle &&
                    _actual.HighlandProceduralTrack98 is not null &&
                    source.Links.TryGetValue(id, out var link) && link.Kuid == HighlandProceduralTrackPlan98.Wire &&
                    source.HighlandCurves98?.ContainsKey(id) == true;
                if (!procedural && (!source.Links.ContainsKey(id) || !resources.Snapshot(id).ResourceLoaded))
                    throw new InvalidDataException("External render owner is not the actual loaded source shape: " + id);
            }
            // Projection modes read link/composite flags and knot incidence,
            // not coordinates. The same immutable native grid owns heights.
            var projection=heldKnot is { } prior && ReferenceEquals(prior.Basis.NativeTerrain.Grids,terrain.Grids)
                ? prior.Previous.Projection! : new NativeSourceProjection(source,terrain,bridge,terrain.Grids.Keys.ToHashSet());
            var branches=heldKnot?.Basis.Branches??NativeRouteJunctionOwner.ReadInitialBranches(source,actualTrk);
            var bridgePorts=heldKnot?.Basis.BridgePorts??NativeBridgePorts98(source,bridge);
            var catalog=NativePortCatalogue98(source,actualTrk,resources,bridge,branches,bridgePorts);
            catalog.ReuseSurveyorSamples98(_previousCurveSamples98);
            var meshes=new List<SurveyorSourceMesh20>();var words=new Dictionary<uint,uint[]>();var bounds=new Dictionary<uint,NativeCellBounds>();var carriedOwners=new Dictionary<uint,uint[]>();var curves=new Dictionary<uint,NativePortCurveState>();
            var nextChunky28=new Dictionary<uint,ChunkyMeshReuse28>();
            var nextChunkyBoards98=new Dictionary<uint,NativeTerrainBoard?>();
            var sameChunkyBoards98=new Dictionary<uint,bool>();
            NativeTerrainBoard? CurrentBoard(uint sector) => terrain.Grids.GetValueOrDefault(sector)?.Board;
            bool SameBoard(uint sector)
            {
                if (sameChunkyBoards98.TryGetValue(sector,out bool same)) return same;
                var current=CurrentBoard(sector);
                same=_chunkyBoards98.TryGetValue(sector,out var previous) &&
                    (ReferenceEquals(current,previous) || current is not null && previous is not null &&
                        current.HasSameHeights98(previous));
                sameChunkyBoards98.Add(sector,same);
                return same;
            }
            void RetainChunky(uint id,ChunkyMeshReuse28 entry)
            {
                nextChunky28.Add(id,entry);
                foreach(uint sector in entry.SampledSectors)
                    if (!nextChunkyBoards98.ContainsKey(sector)) nextChunkyBoards98.Add(sector,CurrentBoard(sector));
            }
            var nextPlain97f11=new Dictionary<uint,PlainMesh97f11>();
            bool memoizePlain = Environment.GetEnvironmentVariable("TRAINZLAB_SURVEYOR_SPLINE_MESH_REUSE97F11") != "0";
            var previousPlainTerrain=_plainTerrain98;
            bool samePlainTerrain=ReferenceEquals(previousPlainTerrain,_terrain);
            bool samePlainLayout=samePlainTerrain || memoizePlain && previousPlainTerrain is not null &&
                SamePlainTerrainLayout98(previousPlainTerrain,_terrain);
            bool? localPlainIndices=null;
            bool LocalPlainIndices() => localPlainIndices ??= samePlainLayout ? _plainIndicesAreLocal98 :
                PlainTerrainIndicesAreLocal98(_terrain);
            var unchangedPlainSections=new Dictionary<(int Start,int Count),bool>();
            bool SameSection(SectionInfo section)
            {
                var key=(section.VertexStart,section.VertexCount);
                if (unchangedPlainSections.TryGetValue(key,out bool same)) return same;
                same=SamePlainTerrainHeights98(previousPlainTerrain!,_terrain,section);
                unchangedPlainSections.Add(key,same);
                return same;
            }
            bool rosworth = _actual.MapId == NativeRouteContent111.Rosworth;
            bool packedSource = rosworth || source.HighlandCurves98 is not null;
            bool coldRosworth = rosworth && _lastBuildPacket98 is null;
            bool indexPaths98 = coldRosworth && Environment.GetEnvironmentVariable("TRAINZLAB_SURVEYOR_COLD_LINEAR98") != "1";
            int workers = coldRosworth && OperatingSystem.IsWindows()
                ? Math.Min(3, RoutePreparation926.Workers) : 1;
            // Surveyor and Driver read the fitted graph and managed asset
            // snapshot here. Keep the height index on the owner before readers start.
            if (workers > 1) _terrain.PrepareSplineHeightIndex98();
            var authoredShades = new Lazy<SourceMaterialEffects96.AuthoredShadeIndex98>(() =>
            {
                using var timing = coldRosworth ? new LoadTiming("Surveyor initial spline shade catalogue") : null;
                return SourceMaterialEffects96.BuildAuthoredShadeIndex98(_actual);
            });
            Func<SourceMaterialEffects96.AuthoredShadeIndex98> readAuthoredShades = () => authoredShades.Value;
            var driverMeshOwners = driverMeshBasis?.Meshes.Where(mesh => mesh.Handle.HasValue)
                .GroupBy(mesh => mesh.Handle!.Value).ToDictionary(group => group.Key,group => group.ToArray());
            var externalStyles = _actual.ExternalSplineLod98?.Styles;
            var externalModules = externalStyles is null ? null : new Dictionary<uint, ExternalSplineLodModule98[]>();
            int emitterCount = 0, parallelBatches = 0, reusedDriverOwners = 0;
            // Only a small group of links can hold raw geometry at once. Their
            // finished meshes have the same compressed backing as the serial path.
            var pending = workers > 1 ? new List<PlainSplineEmission98>(workers * 2) : null;
            var outputs = pending is null ? null : new PlainSplineOutput98[pending.Capacity];
            var workerOptions = new System.Threading.Tasks.ParallelOptions
            {
                MaxDegreeOfParallelism = workers,
                CancellationToken = GpuUploadQueue.ColdToken926,
            };

            Func<float, Vector3> ProjectedArc98(NativePortCurveState state, uint handle)
            {
                var sampled = state.Cache.SamplingCurve();
                return arc =>
                {
                    var p = sampled.PositionAt(arc);
                    uint sector = state.Sector;
                    p = projection.Projection.Project(handle, ref sector, p);
                    return new(p.X + (short)sector * 720f, p.Z, -(p.Y + (short)(sector >> 16) * 720f));
                };
            }

            PlainSplineOutput98 EmitPlain(PlainSplineEmission98 input)
            {
                GpuUploadQueue.CheckColdCancellation922();
                var view=View(source,input.Link,input.Asset,input.Path,terrain);
                var sampledSections=input.ObserveSections ? new HashSet<SectionInfo>() : null;
                IReadOnlyList<SurveyorSourceMesh20> produced;
                if (SplineBuilder.UsesNorthbayFittedRail98(_actual, input.Asset))
                {
                    var state = curves[input.Link.Id];
                    produced = SplineBuilder.BuildNorthbaySurveyorFittedRail98(_actual, input.Asset, state,
                        input.Link.Id, ProjectedArc98(state, input.Link.Id));
                }
                else
                {
                    SplineBuilder.LegacyBentRoadSpan98? exactRoad = null;
                    if (input.Asset.FitLegacyBentRoadBody98)
                    {
                        var state = curves[input.Link.Id];
                        exactRoad = new(state.Cache.SamplingCurve(), state.TraversalLength, ProjectedArc98(state, input.Link.Id));
                    }
                    using (sampledSections is null ? null : view.Terrain.ObserveSplineSections98(sampledSections))
                        produced=SplineBuilder.BuildSurveyorSourceWithShades98(view,input.Link,input.Path,
                            input.PreservesCurve,input.RoadDeck,readAuthoredShades,indexPaths98,
                            input.CapStart98,input.CapEnd98,exactRoad);
                }
                if(produced.Count==0)
                    throw new InvalidDataException("Production source emitter did not reconstruct the current spline: "+input.Link.Id);
                if (packedSource) produced = produced.Select(mesh => mesh.Pack97f11()).ToArray();
                return new(produced,input.Memoize ? new MeshProof98(produced) : null,sampledSections?.ToArray());
            }

            void AdoptPlain(PlainSplineEmission98 input, PlainSplineOutput98 output)
            {
                if (input.Memoize) nextPlain97f11.Add(input.Link.Id, new(input.Asset,input.Path,input.PreservesCurve,
                    input.Curve,input.Sector,terrain.Grids,input.Bridge,input.RoadDeck,output.Proof!,
                    output.Meshes,output.SampledSections,input.CapStart98,input.CapEnd98));
                meshes.AddRange(output.Meshes);
            }

            void FlushPlain()
            {
                if (pending is null || pending.Count == 0) return;
                if (pending.Count == 1)
                    AdoptPlain(pending[0],EmitPlain(pending[0]));
                else
                {
                    parallelBatches++;
                    System.Threading.Tasks.Parallel.For(0,pending.Count,workerOptions,
                        i => outputs![i] = EmitPlain(pending[i]));
                    for (int i = 0; i < pending.Count; i++)
                        AdoptPlain(pending[i],outputs![i]);
                    Array.Clear(outputs!,0,pending.Count);
                }
                pending.Clear();
            }
            // Native stretch 0x606a2c queries endpoint continuation through 0x5ff754/0x5ff7d4.
            bool OpenOtherEnd98(uint knot, AuthoredRouteLink owner) =>
                catalog.Neighbour(knot, owner.Id) is null;
            foreach(var link in source.Links.Values.OrderBy(l=>l.Id))
            {
                var state=catalog.Build(link.Id);var curve=state.Curve??throw new InvalidDataException("Current native source curve did not initialize.");
                if (!float.IsFinite(curve.Length) || curve.Length < 0)
                    throw new InvalidDataException("Invalid source curve " + link.Id);
                bool point = curve.Length == 0 && state.TraversalLength == 0 && link.Kind == "tSkt" &&
                    PointsCoincide(points[link.Start], points[link.End]);
                if (curve.Length == 0 && !point)
                    throw new InvalidDataException("Zero-length source stretch has distinct endpoints or a composite owner: " + link.Id);
                words.Add(link.Id,new[]{state.Sector,BitConverter.SingleToUInt32Bits(state.TraversalLength)}.Concat(curve.Coefficients.Select(BitConverter.SingleToUInt32Bits)).ToArray());bounds.Add(link.Id,state.Bounds);curves.Add(link.Id,state);
                // An actual coincident stretch retains both native sockets and
                // its zero traversal length. There is no span to emit triangles for.
                if (point || _external.Contains(link.Id)) continue;
                if (externalStyles is not null && externalStyles.TryGetValue(link.Kuid, out var lodStyle))
                {
                    if (_lastBuildPacket98 is { } priorLod && priorLod.TerrainSha256 == terrainHash &&
                        priorLod.ExternalLodModules98 is { } oldModules && oldModules.TryGetValue(link.Id, out var retainedLod) &&
                        retainedLod.Length != 0 && ReferenceEquals(retainedLod[0].Asset, lodStyle) &&
                        priorLod.CurveWords[link.Id].AsSpan().SequenceEqual(words[link.Id]) &&
                        priorLod.Projection!.Owners[link.Id] == projection.Owners[link.Id])
                        externalModules!.Add(link.Id, retainedLod);
                    else
                    {
                        var modules = new List<ExternalSplineLodModule98>();
                        SplineBuilder.EmitExternalRouteLodLink98(source, link, lodStyle, _terrain, state,
                            ProjectedArc98(state, link.Id), modules);
                        externalModules!.Add(link.Id, modules.ToArray());
                    }
                    continue;
                }
                if(!_actual.SplineAssets.TryGetValue(link.Kuid,out var asset))throw new InvalidDataException("Actual original spline resource is missing: "+link.Kuid);
                if(link.Kind=="rBkt"&&asset.SourceType.Equals("Rails",StringComparison.OrdinalIgnoreCase)&&asset.CarriedTrackContent is int content)
                {
                    var carried=link.Children.Where(c=>source.Links.TryGetValue(c.Link,out var live)&&assetsByHandle[c.Link].Content==unchecked((uint)content)&&_actual.SplineAssets.TryGetValue(live.Kuid,out var child)&&child.Class=="rail").Select(c=>c.Link).ToArray();
                    // Production BuildBridges2 omits a native Rails guide only
                    // when its actual carried tSkt owns the visible surface.
                    if(carried.Length>0){carriedOwners.Add(link.Id,carried);continue;}
                }
                // Route and bank ordering were checked at admission.
                // Driver still fits its real resource/port owners. Compare the
                // ordered curve words and projection for every shared emission.
                if (driverMeshOwners is not null && driverMeshBasis?.Projection is { } priorProjection &&
                    priorProjection.Owners.TryGetValue(link.Id,out var priorOwner) &&
                    priorOwner == projection.Owners[link.Id] &&
                    driverMeshBasis.CurveWords.TryGetValue(link.Id,out var priorWords) &&
                    priorWords.AsSpan().SequenceEqual(words[link.Id]) &&
                    driverMeshOwners.TryGetValue(link.Id,out var retained))
                {
                    FlushPlain();
                    meshes.AddRange(retained);
                    reusedDriverOwners++;
                    continue;
                }
                if(link.Kind!="rBkt"&&asset.ChunkyTrack is {} profile)
                {
                    FlushPlain();
                    bool preserve=projection.Owners[link.Id].PreservesCurve;
                    bool reusable28=link.Kind=="tSkt";
                    if (reusable28 && _chunkyMeshes28.TryGetValue(link.Id,out var reuse28) &&
                        reuse28.SameInput(words[link.Id],profile,preserve) && reuse28.SampledSectors.All(SameBoard))
                    {
                        if(!reuse28.MeshProof.Matches(reuse28.Meshes))throw new InvalidDataException("An unchanged editor source mesh was mutated outside its owner.");
                        RetainChunky(link.Id,reuse28);meshes.AddRange(reuse28.Meshes);continue;
                    }
                    int firstMesh28=meshes.Count;
                    var sampled=reusable28&&!preserve ? new HashSet<uint>() : null;
                    float Project(Vector3 p)
                    {
                        uint sector=state.Sector;
                        var projected=projection.Projection.Project(link.Id,ref sector,p);
                        // The ref sector is normalized even when its terrain board is absent.
                        sampled?.Add(sector);
                        return projected.Z;
                    }
                    var geometry=NativeChunkyTrack.Generate(curve,state.TraversalLength,profile.Period,profile.Profile,
                        preserve?null:Project, profile.BumpBallast98);
                    void Add(NativeChunkyTrack.Surface surface,int material)
                    {
                        if (material<0 || material>=_actual.Materials.Count) throw new InvalidDataException("Unresolved actual profile material.");
                        var sourceMesh = ChunkySplineSurface98(link.Id, surface, geometry.Origin, state.Sector, material);
                        meshes.Add(packedSource || sourceMesh.Tangents98 is not null ? sourceMesh.Pack97f11() : sourceMesh);
                    }
                    Add(geometry.Rails,profile.RailMaterialId);Add(geometry.Ballast,profile.BallastMaterialId);
                    if (reusable28)
                    {
                        var current28=meshes.Skip(firstMesh28).ToArray();
                        var profileSnapshot=profile with { Profile=(float[])profile.Profile.Clone() };
                        RetainChunky(link.Id,new((uint[])words[link.Id].Clone(),profileSnapshot,preserve,
                            sampled?.ToArray() ?? Array.Empty<uint>(),new MeshProof98(current28),current28));
                    }
                    continue;
                }
                bool preservesCurve = projection.Owners[link.Id].PreservesCurve;
                bool bridgeShape = link.Kind == "rBkt";
                bool roadDeck = bridgeShape && link.Children.Any(child =>
                    source.Links.TryGetValue(child.Link, out var live) &&
                    _actual.SplineAssets.TryGetValue(live.Kuid, out var childAsset) &&
                    childAsset.Class == "road");
                bool sameTerrainOther = (link.Kind == "tSkt" && asset.Class == "other") ||
                    SplineBuilder.UsesNorthbayFittedRail98(_actual, asset);
                bool reusePlain = memoizePlain && (bridgeShape || sameTerrainOther ||
                    link.Kind == "tSkt" && asset.Class is "rail" or "road" or "fence" or "wire" or "trees");
                PlainMesh97f11? previous = reusePlain ? _plainMeshes97f11.GetValueOrDefault(link.Id) : null;
                bool capStart98 = asset.Class != "other" || OpenOtherEnd98(link.Start, link);
                bool capEnd98 = asset.Class != "other" || OpenOtherEnd98(link.End, link);
                bool sameStyle = previous is not null && ReferenceEquals(asset, previous.Asset) &&
                    preservesCurve == previous.PreservesCurve && bridgeShape == previous.Bridge && roadDeck == previous.RoadDeck &&
                    capStart98 == previous.CapStart98 && capEnd98 == previous.CapEnd98;
                if (sameStyle && samePlainTerrain && ReferenceEquals(curve, previous!.Curve) &&
                    previous.Sector == state.Sector && (preservesCurve || ReferenceEquals(terrain.Grids, previous.NativeGrids)))
                {
                    RetainPlain(previous);
                    continue;
                }
                int count=Math.Max(32,(int)MathF.Ceiling(curve.Length/2));if(count>1000000)throw new InvalidDataException("Current spline exceeds bounded geometry capacity.");
                var path=new List<Vector3>();
                for(int i=0;i<=count;i++)
                {
                    var p=curve.PositionAt(curve.Length*i/count);uint sector=state.Sector;p=projection.Projection.Project(link.Id,ref sector,p);
                    var world=new Vector3(p.X+(short)sector*720f,p.Z,-(p.Y+(short)(sector>>16)*720f));
                    if(path.Count==0||path[^1]!=world)path.Add(world);
                }
                if (sameStyle && SamePath97f11(path, previous!.Path) && (samePlainTerrain ||
                    !sameTerrainOther && samePlainLayout && LocalPlainIndices() &&
                    previous.SampledSections is { } sections && sections.All(SameSection)))
                {
                    RetainPlain(previous with { Curve = curve, Sector = state.Sector, NativeGrids = terrain.Grids });
                    continue;
                }
                void RetainPlain(PlainMesh97f11 input)
                {
                    if (!input.Proof.Matches(input.Meshes))
                        throw new InvalidDataException("An unchanged editor spline mesh was mutated outside its owner.");
                    FlushPlain();
                    nextPlain97f11.Add(link.Id, input);
                    meshes.AddRange(input.Meshes);
                }
                var input = new PlainSplineEmission98(link,asset,path,curve,state.Sector,preservesCurve,bridgeShape,
                    roadDeck,reusePlain,reusePlain && !sameTerrainOther && LocalPlainIndices(),capStart98,capEnd98);
                emitterCount++;
                if (pending is null) AdoptPlain(input,EmitPlain(input));
                else
                {
                    pending.Add(input);
                    if (pending.Count == pending.Capacity) FlushPlain();
                }
            }
            FlushPlain();
            if (coldRosworth)
                Console.WriteLine($"loading: Surveyor initial spline emission: {emitterCount} links, {workers} workers, {parallelBatches} parallel batches, {(authoredShades.IsValueCreated ? 1 : 0)} shade catalogue scans, indexed arcs {indexPaths98}");
            if (driverMeshOwners is not null)
                Console.WriteLine($"loading: Rosworth Driver reused {reusedDriverOwners} matching spline owners");
            meshes.AddRange(SplineBuilder.BuildSurveyorPortals20(_actual));
            _chunkyMeshes28=nextChunky28;_chunkyBoards98=nextChunkyBoards98;_plainMeshes97f11=nextPlain97f11;
            _plainTerrain98=nextPlain97f11.Count>0 ? _terrain : null;
            _plainIndicesAreLocal98=localPlainIndices ?? (samePlainLayout && _plainIndicesAreLocal98);
            // Publication also depends on the TRK composite hierarchy, even
            // when the ordered mesh objects are all shared with the last build.
            IReadOnlyList<SurveyorSourceMesh20> packetMeshes=meshes.AsReadOnly();
            if (_lastMeshCollection98 is { } previousMeshes && previousMeshes.Track==hash &&
                previousMeshes.Meshes.Count==meshes.Count)
            {
                bool same=true;
                for (int i=0;i<meshes.Count;i++)
                    if (!ReferenceEquals(meshes[i],previousMeshes.Meshes[i])) { same=false; break; }
                if (same) packetMeshes=previousMeshes.Meshes;
            }
            _lastMeshCollection98=(hash,packetMeshes);
            _previousCurveSamples98 = curves;
            _heldKnotBasis98=new(actualTrk,_terrain,terrain,assetsByHandle,branches,bridge,bridgePorts);
            return _lastBuildPacket98 = new(hash,gnd,terrainHash,points,source.Links,words,bounds,packetMeshes,_external.ToHashSet(),carriedOwners,source,projection,curves)
                { HighlandEndpoints98 = highlandEndpoints, ExternalLodModules98 = externalModules };
        }
        finally{foreach(uint id in source.Links.Keys){var entry=resources[id];if(entry.Initialized)entry.Remove(entry.Asset,null);}}
    }
    private static bool PointsCoincide(SurveyorNativeCoordinate a, SurveyorNativeCoordinate b)
        => a.X + a.SectorX * 720f == b.X + b.SectorX * 720f &&
            a.Y + a.SectorY * 720f == b.Y + b.SectorY * 720f && a.Z == b.Z;

    private SceneAssets View(AuthoredRouteData? source,AuthoredRouteLink link,SplineAssetInfo asset,List<Vector3> path,AuthoredTerrainData? nativeTerrain)
    {
        float[] vertices=path.SelectMany(p=>new[]{p.X,p.Y,p.Z}).ToArray();uint[] edges=Enumerable.Range(0,path.Count-1).SelectMany(i=>new[]{(uint)i,(uint)i+1}).ToArray();
        var data=new TrackData{Vertices=vertices,Edges=edges,Junctions=Array.Empty<uint>()};
        // Style uses the actual original record's pair, not a new resource key.
        var key=link.Kuid.Split(':');var style=new List<SplineStyleRun>{new(){VertexStart=0,VertexCount=path.Count,KuidUser=int.Parse(key[0],System.Globalization.CultureInfo.InvariantCulture),KuidContent=unchecked((int)uint.Parse(key[1],System.Globalization.CultureInfo.InvariantCulture))}};
        var empty=new TrackData{Vertices=Array.Empty<float>(),Edges=Array.Empty<uint>(),Junctions=Array.Empty<uint>()};
        return new(){MapId=_actual.MapId,MapName=_actual.MapName,AssetsDir=_actual.AssetsDir,Terrain=_terrain,Track=asset.Class=="rail"?data:empty,
            Roads=asset.Class=="road"?data:null,Fences=asset.Class=="fence"?data:null,Wires=asset.Class=="wire"?data:null,Trees=asset.Class=="trees"?data:null,Other=asset.Class=="other"?data:null,
            TrackStyles=asset.Class=="rail"?style:new(),RoadStyles=asset.Class=="road"?style:new(),FenceStyles=asset.Class=="fence"?style:new(),WireStyles=asset.Class=="wire"?style:new(),TreeStyles=asset.Class=="trees"?style:new(),OtherStyles=asset.Class=="other"?style:new(),
            AuthoredRoute=source,AuthoredTerrain=nativeTerrain,SourceBridgeSpecifications=_actual.SourceBridgeSpecifications,NativeSplineIdentities=_actual.NativeSplineIdentities,
            SourceLinkPaths=new(){{link.Id,Enumerable.Range(0,path.Count).ToArray()}},LinkHandles=new(){new(){Handle=link.Id,Kind=link.Kind,Class=asset.Class,Kuid=link.Kuid,KnotA=checked((int)link.Start),KnotB=checked((int)link.End),A=new[]{path[0].X,path[0].Y,path[0].Z},B=new[]{path[^1].X,path[^1].Y,path[^1].Z}}},
            Bridges2=new(),LegacyBridges=new(),SplineAssets=_actual.SplineAssets,LocalAddons98=_actual.LocalAddons98,TrackMaterials=_actual.TrackMaterials,Structures=_actual.Structures,Portals=_actual.Portals,Meshes=_actual.Meshes,Placements=_actual.Placements,Consists=_actual.Consists,Materials=_actual.Materials,Textures=_actual.Textures,Counts=_actual.Counts};
    }
}
#endif
