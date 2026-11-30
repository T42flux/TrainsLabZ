using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Original TrainCarSpec bounds to rigid shape (0x53cb54).
/// Bounds must come from the original loaded mesh-resource aggregate, not a
/// rail-fitted actor or an application's render AABB.</summary>
public readonly record struct NativeOffTrackShape(Vector3 Dimensions,Vector3 Offset,Vector3 Centre,
    float Restitution)
{
    public static NativeOffTrackShape FromSpecification(Vector3 minimum,Vector3 maximum,
        Vector3 nativeCentre)
    {
        if(!(minimum.X<maximum.X))return new(new(1.25f,8.5f,2),new(0,0,2),new(0,4,1),.15f);
        minimum.Z=0;
        var dimensions=new Vector3((maximum.X-minimum.X)*.5f,(maximum.Y-minimum.Y)*.5f,(maximum.Z-minimum.Z)*.5f);
        dimensions.X=MathF.Max(dimensions.X,.1f);dimensions.Y=MathF.Max(dimensions.Y,.1f);dimensions.Z=MathF.Max(dimensions.Z,.1f);
        return new(dimensions,new((minimum.X+maximum.X)*.5f,(minimum.Y+maximum.Y)*.5f,(minimum.Z+maximum.Z)*.5f),nativeCentre,.15f);
    }
    /// <summary>TrainCarSpec0x5cb970 default centre producer. The original
    /// caller admits this writer only when both a.limfront/a.limback exist
    /// and minimum.X&lt;maximum.X; a.centerofmass is its generated output.</summary>
    public static Vector3 CentreFromAdmittedBounds(Vector3 minimum,Vector3 maximum)
    {
        float halfY=(maximum.Y-minimum.Y)*.5f;
        float x=(minimum.X+maximum.X)*.5f,y=(minimum.Y+maximum.Y)*.5f;
        y+=halfY*BitConverter.UInt32BitsToSingle(0x3e99999a);
        float z=(0+maximum.Z)*.5f;z*=.5f;return new(x,y,z);
    }
    public NativeOffTrackState CreateState(uint sector,Vector3 actorPosition,
        Quaternion orientation,Vector3 retainedPosition)
        =>NativeOffTrackState.Create(sector,actorPosition,orientation,Dimensions,Offset,Centre,Restitution,retainedPosition);
}
