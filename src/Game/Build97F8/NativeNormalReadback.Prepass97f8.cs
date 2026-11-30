using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Runtime.Jobs;

namespace TrainzLab.Engine;

/// <summary>build97-fix8: while a parallel pre-pass runs, the track-curve catalog is strictly read-only. A curve that is
/// missing or invalidated would be (re)built, and the original build order matters (a link marks itself before reading
/// its neighbours), so instead of building it the pre-pass gives up on that car with <see cref="NotReady"/> and the
/// ordinary ordered path computes it exactly as before.</summary>
internal static class ParallelTrack97f8
{
    [ThreadStatic] internal static bool Active;
    internal sealed class NotReadyException : Exception { }
    internal static readonly NotReadyException NotReady = new();
}

/// <summary>build97-fix8 (many moving cars): the per-car readback's heavy maths - the rail-span orientation, the bogie
/// rotations (track walks and curve samples for every bogie) and the drawn-rail pose with its diagnostic error and rail
/// position - ran for every moving car, one after another, on the main thread. They are pure functions of the car's
/// coordinate, body orientation and the (unchanging during the pass) track, so they are now computed for all cars in
/// parallel on the performance cores first; the ordered loop then takes each result only when its inputs are exactly
/// the same in the same publication (otherwise it computes as before). Everything is published in the original order.
/// TRAINZLAB_READBACK_PARALLEL97F8=0 disables; TRAINZLAB_READBACK_PARALLEL_MIN97F8 sets the car threshold (48).
///
/// <para>Far cars (beyond the draw distance + 600 m, see FarVisuals97f7) also publish their animation pose (wheels,
/// rods, moving parts - only drawn) every 8th frame; the animation itself still advances every step.</para></summary>
public sealed partial class NativeNormalReadback
{
    internal sealed class Pre97f8
    {
        internal long Serial;
        internal NativeTrackCoordinate Coordinate;
        internal bool WantRail, WantBogies, WantPose;
        internal Quaternion BodyOrientation;
        internal sbyte Dir;
        internal long Revision;
        internal long SelectionVersion98;
        internal bool HasRail; internal Quaternion Rail;
        internal bool HasBogies; internal int BogieCount; internal Quaternion[] Bogies = Array.Empty<Quaternion>();
        internal bool HasPose; internal TrackPose RawPose; internal float Error;
        internal bool HasRailPosition; internal TrackPose DirPose; internal Vector3 RailPosition;
    }

    private sealed class PrepassBatch97f8 : ITrainWorkBatch
    {
        internal NativeNormalReadback Owner = null!;
        internal List<Car> Cars = null!;
        internal int Workers = 1;
        public void Execute(int index)
        {
            int n = Cars.Count, start = n * index / Workers, end = n * (index + 1) / Workers;
            bool previous = ParallelTrack97f8.Active;
            ParallelTrack97f8.Active = true;
            try
            {
                for (int i = start; i < end; i++) Owner.PrepareOne97f8(Cars[i]);
            }
            finally { ParallelTrack97f8.Active = previous; }
        }
    }

    private static readonly bool Prepass97f8Enabled =
        string.Equals(Environment.GetEnvironmentVariable("TRAINZLAB_READBACK_PARALLEL97F8"), "1", StringComparison.Ordinal); // build97-fix10: opt-in
    private static readonly int Prepass97f8Minimum =
        int.TryParse(Environment.GetEnvironmentVariable("TRAINZLAB_READBACK_PARALLEL_MIN97F8"), out int minimum97f8) ? minimum97f8 : 48;
    private readonly List<Car> _prepass97f8 = new();
    private readonly PrepassBatch97f8 _prepassBatch97f8 = new();
    private long _publishSerial97f8;
    internal long PrepassCars97f8, PrepassMisses97f8;

    // Far cars' animation pose publication (read by the world step of the next frame; written only here, after the join).
    private static readonly Dictionary<TrainVehicle, int> FarAnimation97f8 = new(ReferenceEqualityComparer.Instance);

    /// <summary>True when this car's animation pose should be published this step (always, unless it is a far car whose
    /// staggered 8th-frame turn has not come).</summary>
    internal static bool AnimationPoseDue97f8(TrainVehicle vehicle)
        => !FarVisualGate97f7 || !FarAnimation97f8.TryGetValue(vehicle, out int slot) || ((_viewFrame97f7 + slot) & 7) == 0;

    private void NoteFarAnimation97f8(Car car)
    {
        if (!FarVisualGate97f7) return;
        bool far = _viewFar97f7 > 0 && car.Published &&
            (car.NativePosition - _viewEye97f7).LengthSquared > _viewFar97f7 * _viewFar97f7;
        if (far) FarAnimation97f8[car.Vehicle] = car.VisualSlot97f7;
        else FarAnimation97f8.Remove(car.Vehicle);
    }

    private static bool SameCoordinate97f8(NativeTrackCoordinate a, NativeTrackCoordinate b)
        => a.Edge == b.Edge && a.Flipped == b.Flipped &&
           BitConverter.SingleToUInt32Bits(a.Distance) == BitConverter.SingleToUInt32Bits(b.Distance);

    private static bool SameQuaternion97f8(Quaternion a, Quaternion b)
        => BitConverter.SingleToUInt32Bits(a.X) == BitConverter.SingleToUInt32Bits(b.X) &&
           BitConverter.SingleToUInt32Bits(a.Y) == BitConverter.SingleToUInt32Bits(b.Y) &&
           BitConverter.SingleToUInt32Bits(a.Z) == BitConverter.SingleToUInt32Bits(b.Z) &&
           BitConverter.SingleToUInt32Bits(a.W) == BitConverter.SingleToUInt32Bits(b.W);

    private static bool SamePose97f8(TrackPose a, TrackPose b)
        => a.Edge == b.Edge && a.Dir == b.Dir && BitConverter.SingleToUInt32Bits(a.S) == BitConverter.SingleToUInt32Bits(b.S);

    /// <summary>Same far-car rule as VisualDue97f7, without counting (used to decide what to precompute).</summary>
    private static bool VisualDuePure97f8(Car car)
    {
        if (!FarVisualGate97f7 || _viewFar97f7 <= 0 || !car.Published) return true;
        if ((car.NativePosition - _viewEye97f7).LengthSquared <= _viewFar97f7 * _viewFar97f7) return true;
        return ((_viewFrame97f7 + car.VisualSlot97f7) & 7) == 0;
    }

    /// <summary>Collect (in order, on this thread) what each car will need, then compute it on the team.</summary>
    private void Prepass97f8(NativeProductionWorld.Manager[] order)
    {
        _publishSerial97f8++;
        FarAnimation97f8Clear();
        _prepass97f8.Clear();
        if (!Prepass97f8Enabled) return;
        long revision = _world.Network.RoutingRevision83;
        long selectionVersion = _binding.Route.Route.Catalog97f5.SelectionVersion97f5;
        foreach (var owner in order)
            foreach (var vehicle in owner.Members)
            {
                if (!_cars.TryGetValue(vehicle, out var car) || !car.Published) continue;
                if (_world.TryGetNativeOffTrack(vehicle, out _)) continue;
                var geometry = car.Geometry;
                if (geometry.Body is not { } body) continue;
                var coordinate = geometry.Coordinate;
                bool changed = !SameCoordinate97f8(coordinate, car.Coordinate) || car.Body != body;
                bool wantRail = (changed || car.VisualStale97f7) && VisualDuePure97f8(car);
                bool wantPose = (changed || !car.PoseValid) && _railPoses is not null;
                if (!changed && !wantRail && !wantPose) continue;
                var pre = car.PrepassData97f8 ??= new Pre97f8();
                pre.Serial = _publishSerial97f8; pre.Coordinate = coordinate;
                pre.WantRail = wantRail; pre.WantBogies = changed; pre.WantPose = wantPose;
                pre.BodyOrientation = body.Orientation; pre.Dir = vehicle.Pose.Dir; pre.Revision = revision;
                pre.SelectionVersion98 = selectionVersion;
                pre.HasRail = pre.HasBogies = pre.HasPose = pre.HasRailPosition = false;
                _prepass97f8.Add(car);
            }
        if (_prepass97f8.Count < Prepass97f8Minimum) { _prepass97f8.Clear(); return; }
        PrepassCars97f8 += _prepass97f8.Count;
        var batch = _prepassBatch97f8;
        batch.Owner = this; batch.Cars = _prepass97f8; batch.Workers = 4;
        try { TrainWorkScheduler.Run(batch, batch.Workers); }
        finally { batch.Cars = null!; _prepass97f8.Clear(); }
    }

    private static void FarAnimation97f8Clear() => FarAnimation97f8.Clear();

    /// <summary>Pure per-car work on a team thread. Any failure (including a curve that still needs building) leaves
    /// that item unset; the ordered path then computes it exactly as before (and raises any genuine error there).</summary>
    private void PrepareOne97f8(Car car)
    {
        var pre = car.PrepassData97f8!;
        NativeAuthoredTrackRoute route = _binding.Route.Route;
        if (pre.WantRail)
        {
            try { pre.Rail = SampleNativeRailOrientation(car); pre.HasRail = true; }
            catch (Exception error) when (error is not OutOfMemoryException) { Interlocked.Increment(ref PrepassMisses97f8); }
        }
        if (pre.WantBogies)
        {
            try
            {
                var parts = car.Vehicle.SourceParts;
                int count = 0;
                foreach (ConsistPartData part in parts) if (part.IsBogey) count++;
                if (pre.Bogies.Length < count) pre.Bogies = new Quaternion[count];
                FillBogieReadback98(car, parts, pre.Bogies, pre);
                pre.BogieCount = count; pre.HasBogies = true;
            }
            catch (Exception error) when (error is not OutOfMemoryException) { Interlocked.Increment(ref PrepassMisses97f8); }
        }
        if (pre.WantPose && _railPoses is { } poses)
        {
            try
            {
                if (poses.TryResolve(pre.Coordinate, out TrackPose pose))
                {
                    var railCentre = RenderPosition(route.SamplePoint(pre.Coordinate).Coordinates);
                    pre.Error = (_world.Network.PositionAt(pose) - railCentre).Length;
                    pre.RawPose = pose; pre.HasPose = true;
                    TrackPose withDir = pose; withDir.Dir = pre.Dir;
                    pre.RailPosition = _world.Network.PositionAt(withDir); pre.DirPose = withDir; pre.HasRailPosition = true;
                }
            }
            catch (Exception error) when (error is not OutOfMemoryException) { Interlocked.Increment(ref PrepassMisses97f8); }
        }
    }

    // ---- consumers in the ordered loop: a result is used only for the same publication and exactly the same inputs ----
    private bool PreRail97f8(Car car, out Quaternion rail)
    {
        rail = default;
        if (car.PrepassData97f8 is not { HasRail: true } pre || pre.Serial != _publishSerial97f8 ||
            pre.Revision != _world.Network.RoutingRevision83 ||
            pre.SelectionVersion98 != _binding.Route.Route.Catalog97f5.SelectionVersion97f5 ||
            !SameCoordinate97f8(pre.Coordinate, car.Geometry.Coordinate)) return false;
        rail = pre.Rail; return true;
    }

    private bool PreBogies97f8(Car car)
    {
        if (car.PrepassData97f8 is not { HasBogies: true } pre || pre.Serial != _publishSerial97f8 ||
            pre.Revision != _world.Network.RoutingRevision83 ||
            pre.SelectionVersion98 != _binding.Route.Route.Catalog97f5.SelectionVersion97f5 ||
            !SameCoordinate97f8(pre.Coordinate, car.Geometry.Coordinate) ||
            !SameQuaternion97f8(pre.BodyOrientation, car.Body.Orientation)) return false;
        if (car.BogieLocal.Length != pre.BogieCount) car.BogieLocal = new Quaternion[pre.BogieCount];
        Array.Copy(pre.Bogies, car.BogieLocal, pre.BogieCount);
        return true;
    }

    private bool PrePose97f8(Car car, out TrackPose pose, out float error)
    {
        pose = default; error = 0;
        if (car.PrepassData97f8 is not { HasPose: true } pre || pre.Serial != _publishSerial97f8 ||
            pre.Revision != _world.Network.RoutingRevision83 ||
            pre.SelectionVersion98 != _binding.Route.Route.Catalog97f5.SelectionVersion97f5 ||
            !SameCoordinate97f8(pre.Coordinate, car.Coordinate)) return false;
        pose = pre.RawPose; error = pre.Error; return true;
    }

    private bool PreRailPosition97f8(Car car, long revision, out Vector3 position)
    {
        position = default;
        if (car.PrepassData97f8 is not { HasRailPosition: true } pre || pre.Serial != _publishSerial97f8 ||
            pre.Revision != revision ||
            pre.SelectionVersion98 != _binding.Route.Route.Catalog97f5.SelectionVersion97f5 ||
            !SamePose97f8(pre.DirPose, car.Pose)) return false;
        position = pre.RailPosition; return true;
    }
}
