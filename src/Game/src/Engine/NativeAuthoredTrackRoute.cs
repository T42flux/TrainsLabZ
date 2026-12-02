using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Native handle/arc domain using authored controls and the initialized
/// junction selector. This domain's flipped=true measures from the authored
/// start knot. It is distinct from the tessellated application's edge domain.
/// Dynamic turntable/resource traversal remains an owning service.</summary>
public sealed class NativeAuthoredTrackRoute(
    IReadOnlyDictionary<uint, NativePortLink> links, NativePortCurveCatalog catalog,
    NativeTerrainProjection? projection = null) : INativeTrackRoute
{
    public NativeTurntableTrackAdapter20261104? Turntables {get;set;}
    /// <summary>build97-fix5: the junction catalogue this route continues through (signal decision reuse).</summary>
    internal NativePortCurveCatalog Catalog97f5 => catalog;
    private NativePortCurveState? lastLengthState931;

    private readonly record struct Exit98(int Edge,bool ForwardFacing,bool ReverseFacing);
    private static readonly bool UseContinuationMemo98=
        Environment.GetEnvironmentVariable("TRAINZLAB_ROUTE_CONTINUATION_MEMO98")!="0";
    private Dictionary<ulong,Exit98>? continuationMemo98;
    private long continuationGeneration98=-1;

    // The bound Driver route owns fixed link endpoints and port membership.
    // Other route providers keep making each query against their own inputs.
    internal void EnableContinuationMemo98()
    {
        if(UseContinuationMemo98)continuationMemo98??=new();
    }

    public bool TryLength(int edge, out float length)
    {
        if (edge >= 0 && links.ContainsKey((uint)edge))
        {
            bool parallel97f8=ParallelTrack97f8.Active; // build97-fix8: no shared one-entry cache while parallel
            var state=!parallel97f8&&lastLengthState931 is{Cache.ControlsValid:true} ready&&ready.Handle931==(uint)edge
                ?ready:catalog.Build((uint)edge);
            if(!parallel97f8)lastLengthState931=state;
            length=state.TraversalLength;return true;
        }
        length = 0; return false;
    }

    public bool TryContinue(NativeTrackCoordinate coordinate, bool forward,
        out int nextEdge, out bool nextFlipped)
    {
        if(Turntables is {} tables)
        {
            if (ParallelTrack97f8.Active && tables.Involves97f5(coordinate.Edge))
                throw ParallelTrack97f8.NotReady;
            var routing=tables.TryContinue(coordinate,forward,out nextEdge,out nextFlipped);
            if(routing!=TurntableRouting.Pass)return routing==TurntableRouting.Forced;
        }
        var own = links[(uint)coordinate.Edge];
        uint knot = forward != coordinate.Flipped ? own.Start : own.End;
        Exit98 exit=SourceExit98(knot,own.Id);
        nextEdge=exit.Edge;
        nextFlipped=forward?exit.ForwardFacing:exit.ReverseFacing;
        return nextEdge>=0;
    }

    private Exit98 SourceExit98(uint knot,uint own)
    {
        if(continuationMemo98 is not { } memo)return ResolveExit98(knot,own);
        long generation=catalog.SelectionVersion97f5;
        bool readOnly=ParallelTrack97f8.Active;
        if(continuationGeneration98!=generation)
        {
            if(readOnly)return ResolveExit98(knot,own);
            memo.Clear();
            continuationGeneration98=generation;
        }
        ulong key=((ulong)knot<<32)|own;
        if(memo.TryGetValue(key,out var cached))return cached;
        var exit=ResolveExit98(knot,own);
        if(!readOnly)memo.Add(key,exit);
        return exit;
    }

    private Exit98 ResolveExit98(uint knot,uint own)
    {
        uint? selected=catalog.Neighbour(knot,own);
        if(selected is not { } id||!links.TryGetValue(id,out var next))
            return new(-1,false,false);
        if(next.Start!=knot&&next.End!=knot)
            throw new InvalidOperationException("Selected native neighbour does not share the owning knot.");
        return new(checked((int)id),next.Start==knot,next.End==knot);
    }

    public NativeSectorPoint Sample(NativeTrackCoordinate coordinate)
        => SamplePoint(coordinate).Coordinates;

    public double CurveDegrees(NativeTrackCoordinate coordinate,uint ownerSector)
        => NativeCurveResistance.SampleSource(this,coordinate,ownerSector);

    public Vector3 Tangent(NativeTrackCoordinate coordinate) => Tangent(coordinate, false);

    internal Vector3 Tangent(NativeTrackCoordinate coordinate, bool followGradient)
    {
        // Original 5eeda0/5ef368 admit a null registry. The released
        // source coordinate is the exact (-1, +0, false) owner tuple.
        if (coordinate.Edge == -1 && BitConverter.SingleToUInt32Bits(coordinate.Distance) == 0 && !coordinate.Flipped)
            return Vector3.Zero;
        if (ParallelTrack97f8.Active && Turntables?.Involves97f5(coordinate.Edge) == true)
            throw ParallelTrack97f8.NotReady;
        var state=catalog.Build((uint)coordinate.Edge);var curve=state.Cache.SamplingCurve();
        float arc = coordinate.Flipped ? coordinate.Distance : state.TraversalLength - coordinate.Distance;
        var tangent = followGradient ? curve.FullTangentAt98(arc) : curve.PlanarTangentAt(arc);
        // Native VNEG flips each sign bit, including positive zero.
        tangent=coordinate.Flipped?tangent:new(-tangent.X,-tangent.Y,-tangent.Z);
        return Turntables?.TransformTangent(coordinate.Edge,tangent)??tangent;
    }

    public NativeVehicleTrackPoint SamplePoint(NativeTrackCoordinate coordinate)
    {
        // Original 5eeda0/5ef368 admit a null registry. The released
        // source coordinate is the exact (-1, +0, false) owner tuple.
        if (coordinate.Edge == -1 && BitConverter.SingleToUInt32Bits(coordinate.Distance) == 0 && !coordinate.Flipped)
            return new(new(0, Vector3.Zero), 1);
        if (ParallelTrack97f8.Active && Turntables?.Involves97f5(coordinate.Edge) == true)
            throw ParallelTrack97f8.NotReady;
        var state = catalog.Build((uint)coordinate.Edge);
        var curve = state.Cache.SamplingCurve();
        var p = curve.PositionAt(coordinate.Flipped ? coordinate.Distance : curve.Length - coordinate.Distance);
        uint sector = state.Sector;
        byte rawFlag = 0;
        if (projection is not null) p = projection.Project((uint)coordinate.Edge, ref sector, p, out rawFlag);
        var point=new NativeVehicleTrackPoint(new(sector,p),rawFlag);
        return Turntables?.TransformPoint(coordinate.Edge,point)??point;
    }

    public Vector3 Position(NativeTrackCoordinate coordinate)
    {
        var sample = Sample(coordinate);
        var p = sample.Position;
        uint sector = sample.Sector;
        float east = p.X + (short)sector * 720f;
        float north = p.Y + (short)(sector >> 16) * 720f;
        return new(east, p.Z, -north);
    }
}
