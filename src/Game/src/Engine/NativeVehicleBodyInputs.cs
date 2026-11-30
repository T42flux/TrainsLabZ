using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Per-vehicle inputs written by GSL wrappers 0x51e1b0/1cc/1e4.
/// This is script-controlled body orientation, not a fabricated spring solver.</summary>
public sealed class NativeVehicleBodyInputs
{
    public byte PitchBasedOnTrack { get; set; } = 1;
    public float PitchBasedOnSpeed { get; set; }
    public float RollBasedOnTrack { get; set; }
    public float CabinSwayAmount { get; set; } = 1;

    public bool Apply(string method, float value)
    {
        switch (method)
        {
            case "SetPitchBasedOnTrack": PitchBasedOnTrack = value != 0 ? (byte)1 : (byte)0; return true;
            case "SetPitchBasedOnSpeed": PitchBasedOnSpeed = value; return true;
            case "SetRollBasedOnTrack": RollBasedOnTrack = value; return true;
            case "SetCabinSwayAmount":
                if(value>=0){CabinSwayAmount=value;return true;}
                return false;
            default: return false;
        }
    }

    public Quaternion Adjust(Quaternion basis, float speed, float lateral)
        => NativeBodyOrientation.Adjust(basis, PitchBasedOnSpeed, speed,
            RollBasedOnTrack, lateral, angles => NativeBodyEuler.FromAngles(angles,
                NativeBodyTrig.Sin, NativeBodyTrig.Cos));

    public NativeVehicleBodyInputs Copy() => new() { PitchBasedOnTrack = PitchBasedOnTrack,
        PitchBasedOnSpeed = PitchBasedOnSpeed, RollBasedOnTrack = RollBasedOnTrack, CabinSwayAmount = CabinSwayAmount };

    public void Restore(NativeVehicleBodyInputs? saved)
    {
        // Absent additive field in application saves uses the captured ctor
        // defaults. This does not reinterpret the original game's save codec.
        if (saved is null) { PitchBasedOnTrack = 1; PitchBasedOnSpeed = RollBasedOnTrack = 0; CabinSwayAmount = 1; return; }
        if (saved.PitchBasedOnTrack > 1 || !float.IsFinite(saved.PitchBasedOnSpeed) ||
            !float.IsFinite(saved.RollBasedOnTrack) || !float.IsFinite(saved.CabinSwayAmount) || saved.CabinSwayAmount<0) throw new InvalidDataException("Invalid saved body inputs");
        PitchBasedOnTrack = saved.PitchBasedOnTrack;
        PitchBasedOnSpeed = saved.PitchBasedOnSpeed;
        RollBasedOnTrack = saved.RollBasedOnTrack;
        CabinSwayAmount = saved.CabinSwayAmount;
    }
}
