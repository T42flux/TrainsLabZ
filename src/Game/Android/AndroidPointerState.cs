namespace TrainzLab.Platform.Android;

/// <summary>Tracks Android IDs, not pointer-array indices. No finger inherits a
/// lifted finger's press. Cancellation releases every contact.</summary>
public sealed class AndroidPointerState
{
    private readonly QueuedPointerInput _queue;
    private readonly Dictionary<int,PlatformPointerSample> _held=new();
    public AndroidPointerState(QueuedPointerInput queue)=>_queue=queue;
    public int? PrimaryPointerId {get;private set;}
    public static (float X,float Y) ToDrawablePixels(float x,float y,PixelSize view,PixelSize drawable)
    {
        if(!view.IsDrawable||!drawable.IsDrawable||!float.IsFinite(x)||!float.IsFinite(y))
            throw new ArgumentException("Pointer conversion requires finite coordinates and drawable dimensions.");
        return(x*drawable.Width/view.Width,y*drawable.Height/view.Height);
    }
    public void Down(in PlatformPointerSample sample)
    {
        if(_held.ContainsKey(sample.PointerId))Cancel(sample.TimeSeconds);
        if(_held.Count==0)PrimaryPointerId=sample.PointerId;
        var down=sample with{Phase=PlatformPointerPhase.Down};
        _held.Add(sample.PointerId,down);_queue.Enqueue(down);
    }
    public void Move(in PlatformPointerSample sample)
    {
        if(!_held.TryGetValue(sample.PointerId,out var held))return;
        var move=sample with{Phase=PlatformPointerPhase.Move,Button=held.Button};
        _held[sample.PointerId]=move;_queue.Enqueue(move);
    }
    public void Up(in PlatformPointerSample sample)
    {
        if(!_held.Remove(sample.PointerId,out var held))return;
        _queue.Enqueue(sample with{Phase=PlatformPointerPhase.Up,Pressure=0,Button=held.Button});
        if(PrimaryPointerId==sample.PointerId)PrimaryPointerId=null;
    }
    public void Cancel(double seconds)
    {
        // One global cancel is atomic at the consumer, including overflow/lifecycle.
        if(_held.Count>0)_queue.Enqueue(_held.Values.First() with
            {Phase=PlatformPointerPhase.Cancel,Pressure=0,TimeSeconds=seconds});
        _held.Clear();PrimaryPointerId=null;
    }
}
