namespace TrainzLab.Engine;

/// <summary>Original manager 0x5804e0..0x580888 nearest-member audio selection.
/// Camera and authored point ownership stay explicit; selected actor +0x8d0
/// is an audio admission flag, not a derailment byte (+0x9b0).</summary>
public static partial class NativeManagerDriverSpatial
{
    private static readonly bool SpatialJobs931=Environment.GetEnvironmentVariable("TRAINZLAB_TRAIN_SPATIAL_JOBS")!="0";
    public readonly record struct Member(uint Identity,byte Derailed,byte Flag);
    public readonly record struct Selection(uint Identity,float Distance);
    public static Selection Update(bool hasCamera,NativeSpatialPosition camera,
        short driverSectorX,short driverSectorY,IReadOnlyList<Member> members,
        Func<Member,NativeSpatialPosition> queryPoint,
        Action<uint,uint,float> publishSelection,Action<uint> requestTrackAudio,
        Action cancelResources,Func<float,float>? librarySqrt=null)
        =>UpdateWithBatch(hasCamera,camera,driverSectorX,driverSectorY,members,
            queryPoint,publishSelection,requestTrackAudio,cancelResources,librarySqrt,null);

    public static Selection UpdateWithBatch(bool hasCamera,NativeSpatialPosition camera,
        short driverSectorX,short driverSectorY,IReadOnlyList<Member> members,
        Func<Member,NativeSpatialPosition> queryPoint,
        Action<uint,uint,float> publishSelection,Action<uint> requestTrackAudio,
        Action cancelResources,Func<float,float>? librarySqrt,
        Action<IReadOnlyList<Member>,uint>? publishBatch,bool parallelDistancePreparation=false)
    {
        if(!hasCamera)return new(0,0);
        if(parallelDistancePreparation&&members.Count>=32&&SpatialJobs931)
            return UpdatePrepared930(camera,driverSectorX,driverSectorY,members,queryPoint,publishSelection,
                requestTrackAudio,cancelResources,librarySqrt,publishBatch);
        var eye=Relative(camera);float nearestDistance=1e10f;uint nearest=0;
        foreach(var member in members)
        {
            if(member.Derailed!=0||member.Flag!=0)continue;
            var p=Relative(queryPoint(member));float x=p.X-eye.X,y=p.Y-eye.Y,z=p.Z-eye.Z;
            float square=y*y;float xSquared=x*x;square+=xSquared;float zSquared=z*z;square+=zSquared;
            float inverse=0;
            if(square!=0)
            {
                float root=MathF.Sqrt(square);
                if(float.IsNaN(root))root=librarySqrt is null?throw new InvalidOperationException("Android sqrtf service required."):librarySqrt(square);
                inverse=1f/root;
            }
            float distance=square*inverse;
            if(nearestDistance>distance){nearestDistance=distance;nearest=member.Identity;}
        }
        if(publishBatch is not null)publishBatch(members,nearest);
        else foreach(var member in members)
            publishSelection(member.Identity,member.Identity==nearest?1u:0u,member.Identity==nearest?1f:0f);
        if(nearest!=0&&nearestDistance<=160)requestTrackAudio(nearest);
        else cancelResources();
        return new(nearest,nearestDistance);

        (float X,float Y,float Z) Relative(NativeSpatialPosition p)
        {
            float xOffset=(float)(p.SectorX-driverSectorX)*720f;
            float yOffset=(float)(p.SectorY-driverSectorY)*720f;
            return(p.X+xOffset,p.Y+yOffset,p.Z+0f);
        }
    }
}
