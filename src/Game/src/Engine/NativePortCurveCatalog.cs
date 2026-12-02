using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Initialized BridgeSpec ownership. Height is the original +0x428
/// config property; a null value means that the typed owner is absent.
/// Resource loading and reference lifecycles remain separate services.</summary>
public readonly record struct NativeBridgePortOwner(float? AssetHeight, float? CompositeHeight);

public sealed class NativePortCurveState
{
    internal uint Handle931;
    public uint Sector { get; internal set; }
    public Vector3 StartDirection { get; internal set; }
    public Vector3 EndDirection { get; internal set; }
    public NativeCurveCache Cache { get; } = new();
    public NativeRailCurve? Curve => Cache.Current;
    /// <summary>0x5fe0b4's 32-segment length, independent of the arc cache.</summary>
    public float TraversalLength { get; internal set; }
    /// <summary>The decoded 0x5fe0b4 33-sample cell bounds of the stretch (0x610090 reads the
    /// same cached bounds at +0x6c).</summary>
    public NativeCellBounds Bounds { get; internal set; }
    internal bool Building;
    internal sbyte PlacementStartBranch98, PlacementEndBranch98;
}

/// <summary>Initialized valid-registry 0x605040 -> 0x604308 -> 0x602dd0.
/// Builds controls from authored knots, declared asset owners and junction state.
/// Dirty-group repair, loaded resource acquisition and terrain are not supplied.</summary>
public sealed class NativePortCurveCatalog
{
    private readonly Dictionary<uint, NativePortLink> _links;
    private readonly Dictionary<uint, NativePortKnot> _knots;
    private readonly IReadOnlyDictionary<uint, NativeBridgePortOwner> _bridges;
    private readonly HashSet<uint> _preferredHandles;
    private readonly NativeRouteResourceOwner? _resources;
    private readonly Dictionary<uint, NativePortCurveState> _states = new();
    private IReadOnlyDictionary<uint, TrainzLab.Assets.HighlandStoredCurve98>? _highlandCurves98;

    internal void BindHighlandCurves98(IReadOnlyDictionary<uint, TrainzLab.Assets.HighlandStoredCurve98> source)
    {
        if (_states.Count != 0 || _highlandCurves98 is not null || !_links.Keys.ToHashSet().SetEquals(source.Keys))
            throw new InvalidDataException("Highland curves must use their untouched native handle domain.");
        _highlandCurves98 = source;
    }
    private IReadOnlyDictionary<uint, NativePortCurveState>? _previousSurveyorSamples98;

    internal void ReuseSurveyorSamples98(IReadOnlyDictionary<uint, NativePortCurveState>? previous)
        => _previousSurveyorSamples98 = previous;

    public NativePortCurveCatalog(IReadOnlyDictionary<uint, NativePortLink> links,
        IReadOnlyDictionary<uint, NativePortKnot> knots,
        IReadOnlyDictionary<uint, NativeBridgePortOwner> bridges,
        IReadOnlySet<uint>? preferredHandles = null, NativeRouteResourceOwner? resources = null)
    {
        _links = links.ToDictionary(p=>p.Key,p=>p.Value); _knots = knots.ToDictionary(p=>p.Key,p=>p.Value); _bridges = bridges;
        _preferredHandles = preferredHandles?.ToHashSet() ?? new HashSet<uint>();
        _resources = resources;
    }

    /// <summary>The loaded bridge/projection owner for a link, or null when the route
    /// initialization supplied no typed owner for it (native definitions are separate).</summary>
    public NativeBridgePortOwner? BridgeOwnerOf(uint handle)
        => _bridges.TryGetValue(handle,out var owner)?owner:null;

    internal void ReverseSurveyorBridge98(uint handle)
    {
        var link = _links[handle];
        _links[handle] = link with { Start = link.End, End = link.Start };
        _states.Clear();
    }

    internal void MoveSurveyorKnot98(uint knot,NativeSectorPoint point)
    {
        _knots[knot]=_knots[knot] with { Point=point };
        // Fit uses a temporary catalogue with only the touched curves built.
        // Their tangents can depend on the moved knot through adjacent ports.
        _states.Clear();
    }

    internal void PublishSurveyorRefitPorts98(uint knot, uint[] handles, byte[] groups, sbyte branch)
    {
        _knots[knot] = _knots[knot] with { Handles = handles, Groups = groups, SelectedBranch = branch };
        // An incident curve can also use a regrouped knot through a neighboring port.
        _states.Clear();
    }

    public sbyte Branch(uint knot)=>_knots[knot].SelectedBranch;

    /// <summary>build97-fix5: counts every change of a knot's selected branch or of the preferred set (the only
    /// state <see cref="Neighbour"/> reads besides the static topology).</summary>
    public long SelectionVersion97f5 { get; private set; }
    public void PublishBranch(uint knot, sbyte branch)
    {
        _knots[knot] = _knots[knot] with { SelectedBranch = branch };
        SelectionVersion97f5++;
    }

    /// <summary>Publish the actual current global preferred set, without a
    /// synthetic invalidation event or a retained caller-owned mutable set.</summary>
    public void PublishPreferred(IReadOnlySet<uint> handles)
    {
        if (handles.Any(h => !_links.ContainsKey(h))) throw new InvalidDataException("Foreign preferred handle.");
        _preferredHandles.Clear(); _preferredHandles.UnionWith(handles);
        SelectionVersion97f5++; // build97-fix5
    }

    /// <summary>Only the recovered branch-byte mutation. Existing control and
    /// sampling generations remain retained until an owning invalidation event.</summary>
    public sbyte CycleBranch(uint knot)
    {
        var value=_knots[knot];
        sbyte branch=NativeJunctionBranch.Cycle(value.Handles,value.Groups,value.SelectedBranch);
        _knots[knot]=value with {SelectedBranch=branch};SelectionVersion97f5++;return branch; // build97-fix5
    }

    public NativePortOwner Owner(uint handle)=>_resources?.Snapshot(handle) ?? _links[handle].Owner;
    private int Compare(uint first,uint second)
        => _resources?.Compare(first,second) ?? _links[first].Owner.Compare(_links[second].Owner);

    /// <summary>Publish actual logical resource ownership. Keeps source flags
    /// and composite membership; does not manufacture resource acquisition or
    /// implicitly replace retained generations.</summary>
    public void PublishResource(uint handle,ulong identity,bool loaded)
    {
        if (_resources is not null) throw new InvalidOperationException("Live resources must use their assignment/lifetime owner.");
        if(loaded&&identity==0)throw new InvalidDataException("A loaded resource needs a logical identity.");
        var link=_links[handle];
        _links[handle]=link with {Owner=link.Owner with {ResourceIdentity=identity,ResourceLoaded=loaded}};
    }

    /// <summary>0x5faac8/0x5fad18 selected neighbour, with explicit initialized
    /// global preferred-handle state. Out-of-range branch selects the last
    /// opposite port. Invalid/dangling repair must precede this operation.</summary>
    public uint? Neighbour(uint knotId, uint currentHandle)
    {
        var knot = _knots[knotId];
        if (knot.Handles.Count != 4 || knot.Groups.Count != 4)
            throw new ArgumentException("A native knot has four ordered ports.");
        if (currentHandle == uint.MaxValue) return null;
        for (int i = 0; i < 4; i++)
            if (knot.Handles[i] != currentHandle && _preferredHandles.Contains(knot.Handles[i]))
                return knot.Handles[i];
        int ownSlot = -1;
        for (int i = 0; i < 4; i++) if (knot.Handles[i] == currentHandle) ownSlot = i;
        if (ownSlot < 0) return null;
        int remaining = knot.SelectedBranch;
        uint? last = null;
        for (int i = 0; i < 4; i++)
        {
            uint handle = knot.Handles[i];
            if (handle == uint.MaxValue || knot.Groups[i] == knot.Groups[ownSlot]) continue;
            if (!_links.ContainsKey(handle)) throw new InvalidOperationException("Dangling port requires registry repair.");
            last = handle;
            if (remaining == 0) return handle;
            remaining--;
        }
        return last;
    }

    internal void SeedPlacementNeighbours98(IReadOnlyDictionary<uint,NativePortCurveState> source,
        IEnumerable<uint> handles,uint draft)
    {
        foreach (uint handle in handles)
            if (handle != draft && source.TryGetValue(handle,out var state) && state.Cache.ControlsValid && !state.Building)
                _states.Add(handle,state);
    }

    public NativePortCurveState Build(uint handle)
    {
        // build97-fix8: read-only while a parallel pre-pass runs (build order matters; the ordered path builds it).
        if (ParallelTrack97f8.Active)
        {
            if (_states.TryGetValue(handle, out var ready97f8) && ready97f8.Cache.ControlsValid && !ready97f8.Building) return ready97f8;
            throw ParallelTrack97f8.NotReady;
        }
        if (_states.TryGetValue(handle, out var existing) &&
            (existing.Cache.ControlsValid || existing.Building)) return existing;
        var link = _links[handle];
        var start = _knots[link.Start]; var end = _knots[link.End];
        // Native marks the cache before evaluating neighbours. Publishing the
        // ordinary directions before overrides preserves recursive ownership.
        var state = existing ?? new NativePortCurveState();
        state.Handle931=handle;
        state.PlacementStartBranch98 = start.SelectedBranch;
        state.PlacementEndBranch98 = end.SelectedBranch;
        state.Sector = start.Point.Sector; state.Building = true;
        state.Cache.BeginControlRebuild();
        _states[handle] = state;
        if (_highlandCurves98 is { } highland)
        {
            var saved = highland[handle];
            state.Sector = saved.Sector;
            state.StartDirection = saved.StartDirection;
            state.EndDirection = saved.EndDirection;
            if (_previousSurveyorSamples98 is { } highlandSamples && highlandSamples.TryGetValue(handle, out var highlandPrior) &&
                highlandPrior.Sector == saved.Sector && highlandPrior.Cache.ControlsValid && !highlandPrior.Building &&
                ReferenceEquals(highlandPrior.Curve, saved.Curve))
            {
                state.Cache.ReplaceControls(saved.Curve);
                state.Bounds = highlandPrior.Bounds;
                state.Building = false;
            }
            else FinishSplineControls98(state, saved.Curve);
            state.TraversalLength = saved.Curve.Length;
            return state;
        }
        var a = Select(start, handle);
        var b = Select(end, handle);
        state.StartDirection = NativePortDirection.FromPoints(a.Point, start.Point, end.Point);
        state.EndDirection = NativePortDirection.FromPoints(b.Point, end.Point, start.Point);
        uint? before = Neighbour(link.Start, handle), after = Neighbour(link.End, handle);
        if ((link.Owner.Flags & 8) != 0)
        {
            var owner = _bridges.GetValueOrDefault(handle);
            if (owner.AssetHeight is { } assetHeight)
            {
                if (!CompatibleHeight(assetHeight, before, false)) state.StartDirection = NativePortAdjustment.Snap(state.StartDirection);
                if (!CompatibleHeight(assetHeight, after, false)) state.EndDirection = NativePortAdjustment.Snap(state.EndDirection);
            }
            else if (owner.CompositeHeight is { } compositeHeight)
            {
                if (!CompatibleHeight(compositeHeight, before, true)) state.StartDirection = NativePortAdjustment.Snap(state.StartDirection);
                if (!CompatibleHeight(compositeHeight, after, true)) state.EndDirection = NativePortAdjustment.Snap(state.EndDirection);
            }
        }
        // End override is evaluated before start in the original coefficient owner.
        if (after is { } e && Compare(handle,e) == 1)
            state.EndDirection = -AverageOpposite(end, handle);
        if (before is { } s && Compare(handle,s) == 1)
            state.StartDirection = -AverageOpposite(start, handle);
        Vector3 InSector(NativeSectorPoint p) => new(
            p.Position.X + ((short)p.Sector - (short)state.Sector) * 720f,
            p.Position.Y + ((short)(p.Sector >> 16) - (short)(state.Sector >> 16)) * 720f,
            p.Position.Z + 0f);
        var curve = NativeRailCurve.FromPortDirections(InSector(start.Point), state.StartDirection,
            InSector(end.Point), -state.EndDirection);
        // Recompute neighbour selection and controls in their original order.
        // Only the deterministic samples of the same cubic and sector are reusable.
        if (_previousSurveyorSamples98 is { } samples && samples.TryGetValue(handle, out var prior) &&
            prior.Sector == state.Sector && prior.Cache.ControlsValid && !prior.Building &&
            prior.Curve is { } priorCurve && curve.HasSameCoefficientBits98(priorCurve))
        {
            state.Cache.ReplaceControls(priorCurve);
            state.TraversalLength = prior.TraversalLength;
            state.Bounds = prior.Bounds;
            state.Building = false;
            return state;
        }
        return FinishSplineControls98(state,curve);
    }

    internal static NativePortCurveState FinishSplineControls98(NativePortCurveState state, NativeRailCurve curve)
    {
        state.Cache.ReplaceControls(curve);
        Vector3 previous = curve.Evaluate(0f);
        // 0x5fe0b4: 33 samples (t=0, 1/32..1) in the start-sector frame; each sample becomes a
        // cell coordinate trunc(coord*0.05) + signed16(sector)*36, unioned into the cached
        // bounds (bit 4 of +0x11d marks it ready in the original).
        short boundsSectorX = (short)state.Sector;
        short boundsSectorY = (short)(state.Sector >> 16);
        int CellOf(float coordinate, short sector)
        {
            float scaled = coordinate * 0.05f;
            int trunc = float.IsNaN(scaled) ? 0 : (int)MathF.Truncate(scaled);
            return trunc + sector * 36;
        }
        int minX = CellOf(previous.X, boundsSectorX);
        int maxX = minX;
        int minY = CellOf(previous.Y, boundsSectorY);
        int maxY = minY;
        float length = 0f;
        for (int i = 1; i <= 32; i++)
        {
            Vector3 point = curve.Evaluate(i * (1f / 32f));
            int cellX = CellOf(point.X, boundsSectorX);
            int cellY = CellOf(point.Y, boundsSectorY);
            if (cellX < minX) minX = cellX; else if (cellX > maxX) maxX = cellX;
            if (cellY < minY) minY = cellY; else if (cellY > maxY) maxY = cellY;
            var delta = point - previous;
            float square = delta.Y * delta.Y;
            square += delta.X * delta.X; square += delta.Z * delta.Z;
            length += square == 0f ? 0f : square * (1f / MathF.Sqrt(square));
            previous = point;
        }
        state.TraversalLength = length;
        state.Bounds = new NativeCellBounds(0, minX, maxX, minY, maxY);
        state.Building = false;
        return state;
    }

    /// <summary>0x603220 local invalidation; the caller supplies the original
    /// affected-node set and classified attached placement notifications.
    /// Junction/resource event production is not inferred here.</summary>
    public bool Invalidate(uint handle, IEnumerable<NativeCurveObserver>? observers = null)
        => _states.TryGetValue(handle, out var state) && state.Cache.Invalidate(observers);

    private bool CompatibleHeight(float ownHeight, uint? neighbour, bool composite)
    {
        if (neighbour is not { } handle) return false;
        var owner = _bridges.GetValueOrDefault(handle);
        float? height = composite ? owner.CompositeHeight : owner.AssetHeight;
        return height is { } other && (ownHeight > 0f) == (other > 0f);
    }

    private NativeSelectedPort Select(NativePortKnot knot,uint current)
    {
        if (_resources is null) return NativePortSelector.Select(knot,current,_links[current].Owner,_links,_knots);
        if (knot.Handles.Count != 4 || knot.Groups.Count != 4) throw new InvalidDataException("Invalid native port slots.");
        byte group = 0;
        for (int i=0;i<4;i++) if (knot.Handles[i]==current) { group=knot.Groups[i]; break; }
        Vector3 sum=Vector3.Zero; int count=0;
        for (int i=0;i<4;i++)
        {
            uint handle=knot.Handles[i];
            if (knot.Groups[i]==group || !_links.TryGetValue(handle,out var link)) continue;
            // The original acquires/releases real shape references for EACH
            // comparison. A readiness snapshot before this loop loses reloads.
            if ((Compare(current,handle)&1)==0) continue;
            uint farId=link.Start==knot.Id?link.End:link.End==knot.Id?link.Start:uint.MaxValue;
            if (!_knots.TryGetValue(farId,out var far)) throw new InvalidOperationException("Dangling live native port.");
            float x=far.Point.Position.X+((short)far.Point.Sector-(short)knot.Point.Sector)*720f;
            float y=far.Point.Position.Y+((short)(far.Point.Sector>>16)-(short)(knot.Point.Sector>>16))*720f;
            float z=far.Point.Position.Z+0f;
            sum=new(sum.X+x,sum.Y+y,sum.Z+z);count++;
        }
        return count==0?new(knot.Point,true,0):new(new(knot.Point.Sector,new(sum.X/count,sum.Y/count,sum.Z/count)),false,count);
    }

    private Vector3 AverageOpposite(NativePortKnot knot, uint current)
    {
        int slot = -1;
        for (int i = 0; i < 4; i++) if (knot.Handles[i] == current) slot = i;
        if (slot < 0) return Vector3.Zero;
        Vector3 sum = Vector3.Zero; int count = 0;
        for (int i = 0; i < 4; i++)
        {
            uint handle = knot.Handles[i];
            if (handle == uint.MaxValue || knot.Groups[i] == knot.Groups[slot]) continue;
            var link = _links[handle]; var state = Build(handle);
            var direction = link.Start == knot.Id ? state.StartDirection : state.EndDirection;
            sum = new(sum.X + direction.X, sum.Y + direction.Y, sum.Z + direction.Z); count++;
        }
        return count == 0 ? sum : new(sum.X / count, sum.Y / count, sum.Z / count);
    }
}
