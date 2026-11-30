namespace TrainzLab.Engine;

/// <summary>ANG1 0x580888..0x5809a0, including 0x580a38/0x580aec.
/// External movement is added to prediction and the displacement excluded from
/// committed momentum. The request producer and current-owner service are separate.</summary>
public sealed class NativeManagerExternalDisplacement(NativeManagerState? sharedState=null)
{
    private readonly NativeManagerState state=sharedState??new();
    public double RemainingSeconds { get=>state.ExternalRemaining; set=>state.ExternalRemaining=value; }
    public double RateMetersPerSecond { get=>state.ExternalRate; set=>state.ExternalRate=value; }

    /// <summary>Native 0x51dfd4 reads controls +0xc and XORs 1. Values are
    /// raw bytes; 255 becomes 254, rather than a Boolean inversion.</summary>
    public static uint QueryOrientation(byte reversed) => (uint)(reversed ^ 1);

    public void Step(float dt, IEnumerable<NativeMotionVehicle> members,
        Func<NativeMotionVehicle, uint> queryOrientation, Action<bool> publishOwner)
    {
        // ARM BLE includes unordered; a NaN duration does not admit movement.
        if (!(RemainingSeconds > 0) || RateMetersPerSecond == 0) return;
        publishOwner(true);
        double elapsed = dt;
        double rate = RateMetersPerSecond;
        double previous = RemainingSeconds;
        RemainingSeconds = previous - elapsed; // Intentionally not clamped.
        double increment = (elapsed < previous ? elapsed : previous) * rate;
        foreach (NativeMotionVehicle member in members)
        {
            if (queryOrientation(member) != 0)
            {
                member.PredictionMeters += increment;
                member.RemainderMeters += increment;
            }
            else
            {
                member.PredictionMeters -= increment;
                member.RemainderMeters -= increment;
            }
        }
        publishOwner(false);
    }
}
