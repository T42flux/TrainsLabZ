using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Original CabinLever1f3fc0 value publication. Limits and angles
/// come from the source control, not a generic throttle range.</summary>
public readonly record struct NativeCabControlPose(float Value,float Fraction,float Angle,Quaternion Orientation)
{
    public static NativeCabControlPose Lever(float input,float minimum,float maximum,float angleMinimum,float angleMaximum)
    {
        if(float.IsNaN(input))input=minimum;
        float value=input>maximum?maximum:input<minimum?minimum:input;
        float fraction=0;
        if(minimum<maximum&&minimum<value)
            fraction=value<maximum?(value-minimum)/(maximum-minimum):1;
        float angle=-(angleMinimum+(angleMaximum-angleMinimum)*fraction);
        Quaternion orientation=NativeBodyEuler.FromAngles(new Vector3(0,0,angle),NativeBodyTrig.Sin,NativeBodyTrig.Cos);
        return new(value,fraction,angle,orientation);
    }

    /// <summary>Original1f6ff4 selects the first nearest normalized notch on
    /// ties. The callback then compares the target against its raw epsilon.</summary>
    public static float NearestNotch(float value,float minimum,float maximum,IReadOnlyList<float> notches)
    {
        float chosen=0,distance=0;
        for(int i=0;i<notches.Count;i++)
        {
            float candidate=notches[i];float delta=MathF.Abs(candidate-(value-minimum)/(maximum-minimum));
            // Original VCMPE/VMOVPL keeps the earlier notch for ties AND unordered comparisons.
            if(i==0||delta<distance){chosen=candidate;distance=delta;}
        }
        return minimum+(maximum-minimum)*chosen;
    }
}
