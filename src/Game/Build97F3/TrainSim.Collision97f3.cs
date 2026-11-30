using System;

namespace TrainzLab.Engine;

/// <summary>build97-fix3: train collisions derail (user: "crashing doesn't derail the train").
/// The original derails a contact pair in TrainCar's live contact query 0x540074: when one car's end is more than 1 m inside
/// the other car, both 0x53a714 receivers run (caller, then candidate). The port's contact solver stops the cars before they
/// overlap that far, so a crash coupled the trains at any speed. A contact that closes faster than the crash speed now takes
/// that same derail branch instead of coupling. The crash speed follows the derailment realism level the same way as the
/// original curve rule (0x54225c: Realistic twice as strict as Arcade, None never): Realistic = the faster of the two cars'
/// coupling speed limits (at least the original 8 m/s), Arcade = twice that. The admission keeps the original world
/// permission and track protection (no derailment on protected track such as bridges).</summary>
public sealed partial class TrainSim
{
    /// <summary>The coupling speed limit every captured original car carries (8 m/s).</summary>
    public const float CollisionBaseSpeed97f3 = 8f;
    public int CollisionDerails97f3 { get; private set; }
    public string LastCollision97f3 { get; private set; } = "";

    /// <summary>Closing speed (m/s) above which a contact derails, for a derailment realism level.</summary>
    public static float CollisionDerailSpeed97f3(int level, float limitA, float limitB)
    {
        if (level <= 0) return float.PositiveInfinity;
        float limit = MathF.Max(CollisionBaseSpeed97f3, MathF.Max(limitA, limitB));
        return level >= 2 ? limit : 2f * limit;
    }

    internal bool TryCollisionDerail97f3(TrainVehicle a, TrainVehicle b, bool af, bool bf, float va, float vb, out string detail)
    {
        detail = "";
        int level = WorldSettings.DerailLevel;
        float threshold = CollisionDerailSpeed97f3(level, a.Spec.MaxCoupleSpeedMps, b.Spec.MaxCoupleSpeedMps);
        if (float.IsPositiveInfinity(threshold)) return false;
        var impact = NativeAutomaticContactPolicy.Evaluate(va, vb, af == bf, a.Spec.MaxCoupleSpeedMps, false, false, 0);
        if (!(impact.RelativeSpeed > threshold)) return false;
        bool da = Admit(a), db = Admit(b);
        if (!da && !db) return false;
        CollisionDerails97f3++;
        if (!TryCompiledVehiclePair(a, b, "Collided"))
        {
            VehicleMessageEndpoint(a).Send("Vehicle", "Collided", 0);
            VehicleMessageEndpoint(b).Send("Vehicle", "Collided", 0);
        }
        detail = $"Collision {a.SourceKey} -> {b.SourceKey}: closing {impact.RelativeSpeed:F1} m/s > crash speed {threshold:F1} m/s " +
                 $"(derail level {level}); derailed {(da ? a.SourceKey : "-")}, {(db ? b.SourceKey : "-")}.";
        LastCollision97f3 = detail;
        Console.WriteLine("collision: " + detail);
        return true;

        bool Admit(TrainVehicle car)
        {
            try { return TryNativeDerailAdmission(car, 0); }
            catch (Exception e) { Console.WriteLine("collision: derail admission refused for " + car.SourceKey + ": " + e.Message); return false; }
        }
    }
}
