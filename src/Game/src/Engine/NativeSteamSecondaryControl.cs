namespace TrainzLab.Engine;

/// <summary>Original SteamEngineControls virtual34=883450. The animation
/// receiver precedes the two changed safety-valve receivers. Their actual
/// sound/effect consumers are explicit callbacks, never synthesized here.</summary>
public static class NativeSteamSecondaryControl
{
    public static void Publish(NativeSteamControlOwner owner,
        NativeVehicleSecondaryControl.Body? physics,double physicalMass20,
        Action<uint,float> animation,Action<byte> lowValve,Action<byte> highValve)
    {
        ArgumentNullException.ThrowIfNull(owner);ArgumentNullException.ThrowIfNull(animation);
        ArgumentNullException.ThrowIfNull(lowValve);ArgumentNullException.ThrowIfNull(highValve);
        float speed=0;
        if(physics is {} body)
            speed=body.Primary10==0&&physicalMass20==0
                ?BitConverter.UInt32BitsToSingle(0x7fc00000):(float)(body.Primary10/physicalMass20);
        animation(BitConverter.SingleToUInt32Bits((float)owner.Wheels.State[1]),speed);
        bool current=owner.Thermal.LowValve.Open;
        if((owner.LowValvePublished!=0)!=current)
        {
            owner.LowValvePublished=current?(byte)1:(byte)0;
            lowValve(owner.LowValvePublished);
        }
        // Reload after the first receiver, matching the native call order.
        current=owner.Thermal.HighValve.Open;
        if((owner.HighValvePublished!=0)!=current)
        {
            owner.HighValvePublished=current?(byte)1:(byte)0;
            highValve(owner.HighValvePublished);
        }
    }
}
