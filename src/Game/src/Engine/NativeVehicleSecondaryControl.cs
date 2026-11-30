namespace TrainzLab.Engine;

/// <summary>Original 0x896188 secondary control receiver. The physics owner's
/// +0x10 and +0x48 values are added in binary64 before division by the header's
/// +0x10 divisor and narrowing to binary32. The elapsed argument is unused.
/// Field names retain offsets until the complete owning solver is integrated.</summary>
public static class NativeVehicleSecondaryControl
{
    public readonly record struct Body(double Primary10,double Additional48);

    public static void Publish<T>(T header,Func<T,Body?> body,
        Func<T,double> divisor,Action<T,uint,float> receiver)
    {
        var owner=body(header);
        double primary=owner?.Primary10??0d;
        double additional=owner?.Additional48??0d;
        double sum=primary+additional;
        double denominator=divisor(header);
        // The captured ARM default-NaN result for finite 0/0 is positive.
        // Desktop division produces a negative NaN. Retain original bits;
        // this does not assert arbitrary incoming NaN payload propagation.
        float value=sum==0d&&denominator==0d
            ?BitConverter.UInt32BitsToSingle(0x7fc00000):(float)(sum/denominator);
        receiver(header,0,value);
    }
}
