namespace TrainzLab.Engine;

/// <summary>Optional readback diagnostics; no simulation clock or owner state.</summary>
public struct NativeReadbackTimings83
{
    public double Body,Rail,Bogies,Pose,Actor;
    public void Add(NativeReadbackTimings83 other)
    {Body+=other.Body;Rail+=other.Rail;Bogies+=other.Bogies;Pose+=other.Pose;Actor+=other.Actor;}
    public object PerFrame(int frames)=>new{bodyMs=Body/frames,railMs=Rail/frames,
        bogiesMs=Bogies/frames,poseMs=Pose/frames,actorMs=Actor/frames};
}
