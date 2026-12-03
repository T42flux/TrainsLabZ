#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.TerrainIntegration;

namespace TrainzLab.Engine.Surveyor.Backend21;

public sealed record SurveyorTerrainKey21(string TrkSha256,string GndSha256,string CpuTerrainSha256,string NativeInputSha256);
public sealed record SurveyorTunnelPath21(uint Handle,string Kuid,IReadOnlyList<Vector3> Points);

/// <summary>Current native curve/projection inputs for the real terrain kernels.
/// No assets.Track, exported curve_geometry.json paths or stale Bridges2 spans.
/// Read-only pits are from the actual retained Scene turntable owner, not a reload
/// of a converted route sidecar. Construction executes no GL or World code.</summary>
public sealed class SurveyorTerrainInputs21
{
    public SceneAssets Assets{get;}
    public SurveyorSourcePacket20 Source{get;}
    public SurveyorTerrainSnapshot Snapshot{get;}
    public SurveyorTerrainKey21 Key{get;}
    public IReadOnlyList<(Vector3 A,Vector3 B)> RailSegments{get;}
    internal IReadOnlyDictionary<uint,(Vector3 A,Vector3 B)[]> RailsByHandle98 { get; }
    public IReadOnlyList<SurveyorTunnelPath21> Tunnels{get;}
    public IReadOnlyList<TurntableRecord> Pits{get;}
    internal IReadOnlyList<LocalRotaryTurntable98.Cut> RotaryCuts98 { get; }
    internal int ReusedPaths98 { get; }
    internal bool ReusedCpuSnapshot98 { get; }

    public SurveyorTerrainInputs21(SceneAssets actual,SurveyorSourcePacket20 source,SurveyorTerrainSnapshot snapshot,IReadOnlyList<TurntableRecord> retainedTables)
        : this(actual,source,snapshot,retainedTables,null) { }

    internal SurveyorTerrainInputs21(SceneAssets actual,SurveyorSourcePacket20 source,SurveyorTerrainSnapshot snapshot,
        IReadOnlyList<TurntableRecord> retainedTables,SurveyorTerrainInputs21? editorBasis,
        IReadOnlyList<LocalRotaryTurntable98.Cut>? rotaryCuts = null)
    {
        Assets=actual;Source=source;Snapshot=snapshot;Pits=retainedTables.ToArray();
        RotaryCuts98 = rotaryCuts?.ToArray() ?? [];
        bool sameSnapshot = editorBasis is not null && ReferenceEquals(actual,editorBasis.Assets) &&
            ReferenceEquals(snapshot,editorBasis.Snapshot) && source.TerrainSha256 == editorBasis.Source.TerrainSha256;
        ReusedCpuSnapshot98 = sameSnapshot;
        Validate(sameSnapshot);
        bool reusePaths = sameSnapshot && source.Projection is { } projection &&
            editorBasis!.Source.Projection is { } priorProjection &&
            projection.Projection.HasSameHeightBoards98(priorProjection.Projection);
        var priorTunnels = reusePaths ? editorBasis!.Tunnels.ToDictionary(path=>path.Handle) : null;
        int reusedPaths = 0;
        var rails=new List<(Vector3,Vector3)>();var tunnels=new List<SurveyorTunnelPath21>();
        var railPaths = new Dictionary<uint,(Vector3 A,Vector3 B)[]>();
        foreach(var link in source.Links.Values.OrderBy(l=>l.Id))
        {
            if(!actual.SplineAssets.TryGetValue(link.Kuid,out var asset))throw new InvalidDataException("Current terrain source has an unresolved native style: "+link.Kuid);
            bool fit=FitsRail98(source,link,asset);
            bool cut=CutsTunnel98(link,asset);
            if (!fit && !cut) continue;
            if (reusePaths && SamePathInputs98(editorBasis!.Source,source,link.Id))
            {
                editorBasis.RailsByHandle98.TryGetValue(link.Id,out var priorRail);
                priorTunnels!.TryGetValue(link.Id,out var priorTunnel);
                if (fit == (priorRail is not null) && cut == (priorTunnel is not null) &&
                    (priorTunnel is null || priorTunnel.Kuid == link.Kuid))
                {
                    if (priorRail is not null)
                    {
                        rails.AddRange(priorRail);
                        railPaths.Add(link.Id,priorRail);
                    }
                    if (priorTunnel is not null) tunnels.Add(priorTunnel);
                    reusedPaths++;
                    continue;
                }
            }
            var path=CurrentPath98(source,link.Id);
            if(fit)
            {
                var segments = Segments98(path);
                rails.AddRange(segments);
                railPaths.Add(link.Id,segments);
            }
            if(cut)
            {
                for(int i=1;i<path.Count;i++)if(new Vector2(path[i].X-path[i-1].X,path[i].Z-path[i-1].Z).LengthSquared<=1e-12f)throw new InvalidDataException("Current tunnel has no valid horizontal volume frame.");
                tunnels.Add(new(link.Id,link.Kuid,path));
            }
        }
        RailSegments=rails.AsReadOnly();RailsByHandle98=railPaths;Tunnels=tunnels.AsReadOnly();
        ReusedPaths98 = reusedPaths;
        Key=new(source.TrkSha256,source.GndSha256,sameSnapshot ? editorBasis!.Key.CpuTerrainSha256 : CpuHash(snapshot),NativeHash());
    }

    internal static bool SamePathInputs98(SurveyorSourcePacket20 before,SurveyorSourcePacket20 after,uint handle)
    {
        if (!before.Links.TryGetValue(handle,out var priorLink) || priorLink.Kuid != after.Links[handle].Kuid ||
            priorLink.Kind != after.Links[handle].Kind ||
            before.Projection!.Owners[handle] != after.Projection!.Owners[handle]) return false;
        var prior = before.NativeCurves[handle];
        var next = after.NativeCurves[handle];
        // The inverse-arc table is derived only from the immutable cubic.
        return prior.Sector == next.Sector && prior.Curve is { } a && next.Curve is { } b &&
            (ReferenceEquals(a,b) || a.HasSameCoefficientBits98(b));
    }

    private void Validate(bool sameValidatedSnapshot = false)
    {
        if (Source.GndSha256 != Snapshot.CurrentGndSha256 ||
            !sameValidatedSnapshot && Source.TerrainSha256 != SurveyorTerrainSurface.TerrainHash(Snapshot.Terrain))
            throw new InvalidDataException("Current native curves/GND/CPU terrain are different source cohorts.");
        if (!sameValidatedSnapshot)
        {
            int vertexWords = Snapshot.TerrainGpuVertices.Length;
            int vertexCount = vertexWords / 12;
            var indices = Snapshot.Terrain.Indices.AsSpan();
            if (vertexWords % 12 != 0 || indices.Length % 3 != 0 ||
                !indices.IsEmpty && (vertexCount == 0 || indices.ContainsAnyExceptInRange(0u,(uint)vertexCount - 1)))
                throw new InvalidDataException("Invalid current CPU terrain geometry.");
        }
        if(Source.Links.Count>0&&(Source.Source?.Sha256!=Source.TrkSha256||Source.Projection is null||!Source.NativeCurves.Keys.ToHashSet().SetEquals(Source.Links.Keys)||!Source.Projection.Owners.Keys.ToHashSet().SetEquals(Source.Links.Keys)))throw new InvalidDataException("Incomplete current native terrain authority.");
        foreach(var table in Pits)if(!Source.Links.ContainsKey(unchecked((uint)table.DeckHandle))||!Source.ExternallyRendered.Contains(unchecked((uint)table.DeckHandle)))throw new InvalidDataException("Retained pit does not have its actual current external deck owner.");
    }
    internal static bool FitsRail98(SurveyorSourcePacket20 source, AuthoredRouteLink link, SplineAssetInfo asset)
    {
        // Shallow fitting is authorised only for ordinary ground-projected rail.
        var owner = source.Projection!.Owners[link.Id];
        return asset.Class == "rail" && link.Kind == "tSkt" && !owner.Composite && !owner.BridgeNode &&
            !owner.PreservesCurve && !source.ExternallyRendered.Contains(link.Id);
    }

    internal static bool CutsTunnel98(AuthoredRouteLink link, SplineAssetInfo asset)
        => link.Kind == "rBkt" && asset.SourceType.Equals("Tunnels", StringComparison.OrdinalIgnoreCase);

    internal static (Vector3 A,Vector3 B)[] Segments98(IReadOnlyList<Vector3> path)
    {
        var segments = new (Vector3 A,Vector3 B)[path.Count - 1];
        for (int i = 0; i < segments.Length; i++) segments[i] = (path[i],path[i+1]);
        return segments;
    }

    internal static IReadOnlyList<Vector3> CurrentPath98(SurveyorSourcePacket20 source, uint handle)
    {
        var state=source.NativeCurves[handle];var curve=state.Curve??throw new InvalidDataException("Current native curve is not initialised.");
        if(!float.IsFinite(curve.Length)||curve.Length<=0)throw new InvalidDataException("Current curve has no positive finite length.");
        // The production source exporter uses at most5m per path segment; keep
        // that sampling contract, with the current native inverse-arc evaluator.
        int count=Math.Max(1,(int)MathF.Ceiling(curve.Length/5f));if(count>1000000)throw new InvalidDataException("Current terrain path exceeds bounded capacity.");
        var result=new List<Vector3>();
        for(int i=0;i<=count;i++)
        {
            var p=curve.PositionAt(curve.Length*i/count);uint sector=state.Sector;p=source.Projection!.Projection.Project(handle,ref sector,p);
            var world=new Vector3(p.X+(short)sector*720f,p.Z,-(p.Y+(short)(sector>>16)*720f));
            if(!float.IsFinite(world.X)||!float.IsFinite(world.Y)||!float.IsFinite(world.Z))throw new InvalidDataException("Nonfinite current native terrain path.");
            if(result.Count==0||result[^1]!=world)result.Add(world);
        }
        if(result.Count<2)throw new InvalidDataException("Current projected path collapsed; no Forward0/chord substitute is admitted.");return result.AsReadOnly();
    }
    public static string CpuHash(SurveyorTerrainSnapshot snapshot)
    {
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        RoutePreparation926.AppendGeometryBytes(hash, MemoryMarshal.AsBytes(snapshot.TerrainGpuVertices.AsSpan()));RoutePreparation926.AppendGeometryBytes(hash, MemoryMarshal.AsBytes(snapshot.Terrain.Indices.AsSpan()));RoutePreparation926.AppendGeometryBytes(hash, MemoryMarshal.AsBytes(snapshot.Terrain.Vertices.AsSpan()));
        using var meta=new MemoryStream();using(var writer=new BinaryWriter(meta,System.Text.Encoding.UTF8,true))foreach(var section in snapshot.Terrain.Sections){writer.Write(section.H);writer.Write(section.V);writer.Write(section.VertexStart);writer.Write(section.VertexCount);writer.Write(section.IndexStart);}
        hash.AppendData(meta.ToArray());return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }
    private string NativeHash()
    {
        using var bytes=new MemoryStream();using(var writer=new BinaryWriter(bytes,System.Text.Encoding.UTF8,true))
        {
            foreach(var link in Source.Links.Values.OrderBy(l=>l.Id))
            {
                writer.Write(link.Id);var state=Source.NativeCurves[link.Id];writer.Write(state.Sector);writer.Write(state.TraversalLength);
                var curve=state.Curve??throw new InvalidDataException("Actual native controls were invalidated during terrain preparation.");foreach(float value in curve.Coefficients)writer.Write(value);
                var owner=Source.Projection!.Owners[link.Id];writer.Write(owner.Mode);writer.Write(owner.PreservesCurve);
                var asset=Assets.SplineAssets[link.Kuid];writer.Write(asset.Class);writer.Write(asset.SourceType);
                if(asset.SourceType.Equals("Tunnels",StringComparison.OrdinalIgnoreCase))foreach(var mesh in SplineBuilder.MainModule(Assets,asset)){writer.Write(mesh.MeshId);var data=Assets.Meshes[mesh.MeshId];foreach(float value in new[]{data.AabbMin.X,data.AabbMin.Y,data.AabbMin.Z,data.AabbMax.X,data.AabbMax.Y,data.AabbMax.Z})writer.Write(value);}
            }
            foreach(var table in Pits){writer.Write(table.DeckHandle);writer.Write(table.Pivot.X);writer.Write(table.Pivot.Y);writer.Write(table.Pivot.Z);writer.Write(table.RingRadiusM);}
            foreach (var cut in RotaryCuts98)
            {
                writer.Write(cut.Owner.Member);
                writer.Write(cut.Owner.Id);
                writer.Write(cut.MinX);
                writer.Write(cut.MaxX);
                writer.Write(cut.MinZ);
                writer.Write(cut.MaxZ);
            }
        }
        return Convert.ToHexString(SHA256.HashData(bytes.ToArray())).ToLowerInvariant();
    }
    public void AssertUnchanged()
    {
        // Preserve both byte streams and the per-boundary validation. On
        // large routes one joined reader can hash the immutable CPU snapshot
        // while this owner validates the original terrain and index bounds.
        string cpuHash;
        if (RoutePreparation926.Workers > 1 && Snapshot.Terrain.Indices.Length >= 1_048_576)
        {
            using var cpu = new RoutePreparation926.Joined<string>(() => CpuHash(Snapshot));
            Validate();
            cpuHash = cpu.Result;
        }
        else
        {
            Validate();
            cpuHash = CpuHash(Snapshot);
        }
        if (cpuHash != Key.CpuTerrainSha256 || NativeHash() != Key.NativeInputSha256)
            throw new InvalidOperationException("Current terrain source changed after staging.");
    }
}
#endif
