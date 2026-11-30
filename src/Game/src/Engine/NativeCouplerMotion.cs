namespace TrainzLab.Engine;

/// <summary>State consumed by the original ANG1 longitudinal schedule. Endpoint
/// accumulators are the native +0x28 values; their commit readback divides by dt².
/// Geometry and membership are supplied by the owning vehicle graph.</summary>
public sealed class NativeMotionVehicle
{
    public string Id { get; set; } = "";
    public double MassKg { get; set; }
    public double MomentumKgMps { get; set; }
    public NativeMotionVehicle? Front { get; set; }
    public NativeMotionVehicle? Rear { get; set; }
    public bool FrontConnected { get; set; }
    public bool RearConnected { get; set; }
    public double FrontGapMeters { get; set; }
    public double RearGapMeters { get; set; }
    public float SlackMeters { get; set; } = .08f;
    public bool HasControls { get; set; } = true;
    public bool HasManager { get; set; } = true;
    public bool HasPhysics { get; set; } = true;
    public bool Frozen { get; set; }
    /// <summary>Native vehicle +0xb30 word. The decoded deferral (0x5467f0) stores 1 when
    /// the owner enters the world+0xcc0 set; the retire pass 0x51fadc increments it once per
    /// world tick, and above 0x10 it sets the +0x22c bit-30 capability and dispatches the
    /// owner endpoint. A non-zero word blocks this solver's commit (and the gap refresh), so
    /// the bool is only a fixture-compatible view of the word, never a separate store.
    /// Distinct from the actor's +0x8d0 audio-admission flag and +0x9b0 derail flag.</summary>
    public int MotionBlockerWord { get; set; }
    /// <summary>The decoded +0xb30 != 0 test. Reading derives from the word; assigning maps
    /// true to word 1 and false to 0 so existing fixtures keep their meaning.</summary>
    public bool HasMotionBlocker
    {
        get => MotionBlockerWord != 0;
        set => MotionBlockerWord = value ? 1 : 0;
    }
    public double PredictionMeters { get; set; }
    public double CorrectionMeters { get; set; }
    /// <summary>Legacy name for native +0x5d8: train-produced external
    /// displacement excluded from momentum, not a track-traversal leftover.</summary>
    public double RemainderMeters { get; set; }
    public double FrontAccumulator { get; set; }
    public double RearAccumulator { get; set; }
    public double FrontReadback { get; set; }
    public double RearReadback { get; set; }
}

/// <summary>ANG1 0x4139ec / 0x5369c8 / 0x51da28 schedule. This solver has no
/// invented spring coefficient, damage threshold or geometry implementation.</summary>
public static class NativeCouplerMotion
{
    public const int ConstraintPasses = 30;
    public const double CorrectionFraction = 0.10000000149011612;

    /// <summary>0x57fb54's train-level producer adds the same signed external
    /// displacement to +0x5d0 and +0x5d8. The owner supplies direction/timing.</summary>
    public static void AddExternalDisplacement(NativeMotionVehicle vehicle, double displacement)
    {
        vehicle.PredictionMeters += displacement;
        vehicle.RemainderMeters += displacement;
    }

    public static void Predict(NativeMotionVehicle vehicle, float dt)
    {
        vehicle.CorrectionMeters = 0;
        vehicle.FrontAccumulator = 0;
        vehicle.RearAccumulator = 0;
        if (!vehicle.HasControls || !vehicle.HasManager || vehicle.Frozen)
            return;
        double momentum = vehicle.HasPhysics ? vehicle.MomentumKgMps : 0;
        vehicle.PredictionMeters += ((double)dt * momentum) / vehicle.MassKg;
    }

    public static void Constrain(NativeMotionVehicle vehicle)
    {
        if (!vehicle.HasControls || !vehicle.HasManager || vehicle.Frozen)
            return;
        NativeMotionVehicle? front = vehicle.Front;
        NativeMotionVehicle? rear = vehicle.Rear;
        NativeMotionVehicle? activeFront = null;
        NativeMotionVehicle? activeRear = null;
        double frontError = 0, rearError = 0;
        if (front is not null)
        {
            double sign = front.Front == vehicle ? -1 : 1;
            double error = (vehicle.FrontGapMeters - vehicle.PredictionMeters) +
                front.PredictionMeters * sign;
            if (error < 0)
            {
                activeFront = front;
                frontError = error;
            }
            else if ((double)vehicle.SlackMeters < error && vehicle.FrontConnected)
            {
                activeFront = front;
                frontError = error - (double)vehicle.SlackMeters;
            }
        }
        if (rear is not null)
        {
            double sign = rear.Front == vehicle || rear.Rear != vehicle ? 1 : -1;
            double error = (vehicle.RearGapMeters + vehicle.PredictionMeters) -
                rear.PredictionMeters * sign;
            if (error < 0)
            {
                activeRear = rear;
                rearError = -error;
            }
            else if ((double)vehicle.SlackMeters < error && vehicle.RearConnected)
            {
                activeRear = rear;
                rearError = (double)vehicle.SlackMeters - error;
            }
        }
        double ownCorrection = 0;
        if (activeFront is not null)
        {
            double correction = (frontError * CorrectionFraction) /
                (activeFront.MassKg + vehicle.MassKg);
            ownCorrection = 0 + activeFront.MassKg * correction;
            Accumulate(vehicle, activeFront, correction, correction);
        }
        if (activeRear is not null)
        {
            double correction = (rearError * CorrectionFraction) /
                (activeRear.MassKg + vehicle.MassKg);
            ownCorrection += activeRear.MassKg * correction;
            Accumulate(vehicle, activeRear, correction, -correction);
        }
        vehicle.CorrectionMeters += ownCorrection;
    }

    private static void Accumulate(NativeMotionVehicle vehicle,
        NativeMotionVehicle neighbor, double correction, double accumulator)
    {
        bool atFront = neighbor == vehicle.Front;
        double sign = atFront ? (neighbor.Front == vehicle ? -1 : 1) :
            (neighbor.Front != vehicle && neighbor.Rear == vehicle ? -1 : 1);
        neighbor.CorrectionMeters -= sign * (0 + correction * vehicle.MassKg);
        if (atFront)
            vehicle.FrontAccumulator += accumulator;
        else
            vehicle.RearAccumulator += accumulator;
        if (neighbor.Front == vehicle)
            neighbor.FrontAccumulator += accumulator;
        else if (neighbor.Rear == vehicle)
            neighbor.RearAccumulator += accumulator;
    }

    public static void Solve(IReadOnlyList<NativeMotionVehicle> vehicles, float dt)
    {
        // Production supplies an operation-local array. Keep all 30 ordered
        // passes, but avoid 61 interface enumerators and per-car interface calls.
        // Non-array callers retain their original enumeration semantics.
        if (vehicles is NativeMotionVehicle[] ordered)
        {
            for (int i = 0; i < ordered.Length; i++) Predict(ordered[i], dt);
            for (int pass = 0; pass < ConstraintPasses; pass++)
            {
                for (int i = 0; i < ordered.Length; i++) Constrain(ordered[i]);
                for (int i = 0; i < ordered.Length; i++)
                {
                    var vehicle = ordered[i];
                    vehicle.PredictionMeters += vehicle.CorrectionMeters;
                    vehicle.CorrectionMeters = 0;
                }
            }
            return;
        }
        foreach (NativeMotionVehicle vehicle in vehicles)
            Predict(vehicle, dt);
        for (int pass = 0; pass < ConstraintPasses; pass++)
        {
            foreach (NativeMotionVehicle vehicle in vehicles)
                Constrain(vehicle);
            foreach (NativeMotionVehicle vehicle in vehicles)
            {
                vehicle.PredictionMeters += vehicle.CorrectionMeters;
                vehicle.CorrectionMeters = 0;
            }
        }
    }

    /// <summary>Native 0x540c68 arithmetic. The owner advances its actual graph
    /// by the binary32-rounded movement. The saved +0x5d8 is external movement
    /// already included in prediction; traversal does not produce this field.
    /// Gap refresh and notifications belong to that owner, not to this solver.</summary>
    public static void Commit(NativeMotionVehicle vehicle, float dt,
        Action<NativeMotionVehicle, double> advance,
        Func<NativeMotionVehicle, double, double>? movementFilter = null,
        Action<NativeMotionVehicle,double,float>? physicsCommit = null)
    {
        if (!vehicle.HasControls || !vehicle.HasManager || vehicle.Frozen ||
            dt <= 0 || vehicle.MotionBlockerWord != 0)
        {
            vehicle.CorrectionMeters = 0;
            vehicle.PredictionMeters = 0;
            return;
        }
        double prediction = vehicle.PredictionMeters;
        vehicle.PredictionMeters = 0;
        vehicle.CorrectionMeters = 0;
        double remainder = vehicle.RemainderMeters;
        vehicle.RemainderMeters = 0;
        double elapsed = (double)dt;
        vehicle.RearReadback = vehicle.RearAccumulator / (elapsed * elapsed);
        vehicle.FrontReadback = vehicle.FrontAccumulator / (elapsed * elapsed);
        double movement = (double)(float)prediction;
        if (movementFilter is not null) movement = movementFilter(vehicle, movement);
        advance(vehicle, movement);
        if (vehicle.HasPhysics)
        {
            double committedMomentum=((prediction - remainder) * vehicle.MassKg) / elapsed;
            vehicle.MomentumKgMps=committedMomentum;
            // Original540dcc and540de4 call89a418 twice, reloading the
            // physics pointer between calls. Steam's virtual38 advances its
            // wheel angle on BOTH calls; do not deduplicate this sequence.
            physicsCommit?.Invoke(vehicle,committedMomentum,dt);
            if(vehicle.HasPhysics)physicsCommit?.Invoke(vehicle,committedMomentum,dt);
        }
    }
}
