namespace TrainzLab.Engine;

/// <summary>Original GameplayMenu39f220/39f398. Rectangles are normalized
/// Display endpoints; the caller supplies the original shared UI frame delta.
/// Content opacity and the two frame bitmaps' opacity are independent stores.</summary>
internal sealed class NativeGameplayMenuMotion83
{
    internal readonly record struct Rect(float Left,float Top,float Right,float Bottom);
    internal Rect Rectangle {get;private set;}=new(0,0,1,1);
    internal Rect Target {get;private set;}
    internal float Opacity {get;private set;}
    internal float FrameOpacity {get;private set;}
    internal float TargetOpacity {get;private set;}
    internal float TargetFrameOpacity {get;private set;}
    internal float Remaining {get;private set;}
    internal bool Initialized {get;private set;}
    internal float ContentInset {get;private set;}
    internal const float Duration=.3f; // original2e5aec/2e5c08 literal

    internal void Set(float opacity,float frameOpacity,Rect rectangle,float duration=Duration)
    {
        // Repeated layout requests do not restart an unchanged transition.
        if(Initialized&&TargetOpacity==opacity&&TargetFrameOpacity==frameOpacity&&Target==rectangle&&Remaining<=duration)return;
        TargetOpacity=opacity;TargetFrameOpacity=frameOpacity;Target=rectangle;Remaining=duration;
        if(Initialized)return;
        Rectangle=rectangle;Initialized=true;ContentInset=FrameOpacity>0?5:0;
    }
    internal void Advance(float delta)
    {
        ContentInset=FrameOpacity>0?5:0;
        if(Remaining>delta)
        {
            float weight=delta/Remaining,other=1-weight;
            static float Lerp(float target,float current,float weight,float other)=>weight*target+other*current;
            Rectangle=new(Lerp(Target.Left,Rectangle.Left,weight,other),Lerp(Target.Top,Rectangle.Top,weight,other),
                Lerp(Target.Right,Rectangle.Right,weight,other),Lerp(Target.Bottom,Rectangle.Bottom,weight,other));
            Remaining-=delta;
            Opacity=Lerp(TargetOpacity,Opacity,weight,other);FrameOpacity=Lerp(TargetFrameOpacity,FrameOpacity,weight,other);
        }
        else{Rectangle=Target;Remaining=0;Opacity=TargetOpacity;FrameOpacity=TargetFrameOpacity;}
    }
}
