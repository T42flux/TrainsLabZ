namespace TrainzLab.Engine;

/// <summary>Original signal.gsl findApproachingTrain and Vehicle.GetVelocity52605c.
/// Native velocity is the member physics window's momentum/mass, not a signed
/// application consist speed or a velocity transformed into search coordinates.</summary>
public static class NativeSignalApproachPolicy83
{
    public static float VehicleVelocity(NativeMemberMotionSample? physics)
        =>physics is null?0f:(float)physics.SpeedMetresPerSecond();
    public static bool AcceptVehicle(bool facing,float velocity)
        =>facing?velocity<.01f:velocity>-.01f;
    public static bool StopAtSignal(int maximum,ref int seen)
        =>maximum>0&&++seen>maximum;
}
