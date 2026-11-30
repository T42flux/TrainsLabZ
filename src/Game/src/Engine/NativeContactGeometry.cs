using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Decision body of TrainCar's live contact query 0x540074.
/// Candidate discovery follows track topology; this evaluates its cached points.</summary>
public static class NativeContactGeometry
{
    public readonly record struct Result(bool CandidateRetained,bool Separated,bool Derail);
    private static float PlanarDistance(Vector3 a,Vector3 b)
    {
        var d=a-b;
        float squared=d.Z*d.Z+d.X*d.X;
        return squared==0?0:squared*(1f/MathF.Sqrt(squared));
    }
    public static Result Evaluate(Vector3 centre,Vector3 endpoint,Vector3 otherFront,
        Vector3 otherRear,float maxGapSelf,float maxGapOther)
    {
        float front=PlanarDistance(endpoint,otherFront),rear=PlanarDistance(endpoint,otherRear);
        float own=PlanarDistance(centre,endpoint);
        float centreFront=PlanarDistance(centre,otherFront),centreRear=PlanarDistance(centre,otherRear);
        bool derail=own>Math.Min(centreFront,centreRear)+1f;
        if(front>1 && rear>1 && own<centreFront && own<centreRear)
            return new(false,false,derail);
        return new(true,Math.Min(maxGapSelf,maxGapOther)<Math.Min(front,rear),derail);
    }
}
