namespace TrainzLab.Engine;

/// <summary>0x57fde8..0x57fe18, with original out-of-line moving/stopped
/// branches. Incoming speed is already absolute. This is message/counter
/// policy, not a brake, momentum reset or stationary-stock hold force.</summary>
public sealed class NativeManagerMovementNotifications(NativeManagerState? sharedState=null)
{
    private readonly NativeManagerState state=sharedState??new();
    public int StationaryFrames { get=>state.StationaryFrames; set=>state.StationaryFrames=value; } // +0x1f0, signed comparison
    public byte Stopped { get=>state.Stop; set=>state.Stop=value; } // +0x1ec
    public byte Started { get=>state.Started; set=>state.Started=value; } // +0x1ed
    public void Update(float speed,Func<string,string,bool> create,
        Action<string> enqueue,Action<string> release)
    {
        if(speed<.1f)
        {
            if(StationaryFrames<=9)StationaryFrames++;
            else if(Stopped==0){Stopped=1;Send("StoppedMoving");}
        }
        else if(speed>.13f)
        {
            StationaryFrames=0;
            if(Stopped!=0){Started=1;Stopped=0;Send("StartedMoving");}
        }
        void Send(string name)
        {
            bool temporary=create("Train",name);
            enqueue(name);
            if(temporary)release(name);
        }
    }
}
