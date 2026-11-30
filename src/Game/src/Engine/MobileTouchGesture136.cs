using TrainzLab.Platform;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Touch ownership lasts until every ID lifts. UI ownership is sticky;
/// multiple contacts never synthesize buttons, wheel events, commands or taps.</summary>
internal sealed class MobileTouchGesture136
{
    private readonly Dictionary<int,PlatformPointerSample> _contacts=new();
    private int _a=-1,_b=-1;
    private float _distance;
    private bool _blocked,_multiple;
    private float _travelX,_travelY;
    private Vector2 _viewport=Vector2.One;
    public bool SingleDragged {get;private set;}
    public int Count=>_contacts.Count;
    public bool SuppressTap=>_multiple;
    public bool OwnsWorld=>!_blocked&&_contacts.Count>0;
    public bool StartedWorld {get;private set;}
    public bool WorldGestureAllowed=>StartedWorld&&!_blocked;
    public float PinchLogRatio {get;private set;}
    public float MidpointX {get;private set;}
    public float MidpointY {get;private set;}
    public float DragX {get;private set;}
    public float DragY {get;private set;}
    public float NormalizedDragX91 {get;private set;}
    public float NormalizedDragY91 {get;private set;}
    public float RoamingDeltaY91 {get;private set;}
    public float RoamingTwist91 {get;private set;}
    public float RoamingSpanLog91 {get;private set;}
    public void SetViewport91(float width,float height)
    {
        if(!float.IsFinite(width)||!float.IsFinite(height)||width<=0||height<=0){Block();return;}
        var next=new Vector2(width,height);
        if(next!=_viewport&&Count>0)Block();
        _viewport=next;
    }
    public void Cancel()
    {_contacts.Clear();_a=_b=-1;_distance=0;_blocked=false;_multiple=false;StartedWorld=false;SingleDragged=false;_travelX=_travelY=0;BeginFrame();}
    public void BeginFrame()
    {PinchLogRatio=DragX=DragY=NormalizedDragX91=NormalizedDragY91=RoamingDeltaY91=RoamingTwist91=RoamingSpanLog91=0;}
    public void Block(){_blocked=true;BeginFrame();}
    public void Accept(in PlatformPointerSample sample,bool canStartWorld)
    {
        if(sample.Kind!=PlatformPointerKind.Touch)return;
        if(sample.Phase==PlatformPointerPhase.Cancel){Cancel();return;}
        if(sample.Phase==PlatformPointerPhase.Down)
        {
            if(_contacts.Count==0){_blocked=!canStartWorld;StartedWorld=canStartWorld;_multiple=false;}
            else if(!canStartWorld)_blocked=true;
            _contacts[sample.PointerId]=sample;_multiple|=_contacts.Count>1;Rebase();return;
        }
        if(!_contacts.TryGetValue(sample.PointerId,out var previous))return;
        if(sample.Phase==PlatformPointerPhase.Up)
        {
            Accept(sample with{Phase=PlatformPointerPhase.Move},canStartWorld);
            _contacts.Remove(sample.PointerId);Rebase();return;
        }
        bool pair=_b>=0&&(sample.PointerId==_a||sample.PointerId==_b);
        var oldA=pair?_contacts[_a]:default;var oldB=pair?_contacts[_b]:default;
        _contacts[sample.PointerId]=sample;
        if(_blocked)return;
        if(_contacts.Count==1)
        {
            float dx=sample.X-previous.X,dy=sample.Y-previous.Y;
            MidpointX=sample.X;MidpointY=sample.Y;
            DragX+=dx;DragY+=dy;_travelX+=dx;_travelY+=dy;
            NormalizedDragX91+=sample.X/_viewport.X-previous.X/_viewport.X;
            NormalizedDragY91+=sample.Y/_viewport.Y-previous.Y/_viewport.Y;
            SingleDragged|=_travelX*_travelX+_travelY*_travelY>PointerRouter.CameraGestureSlopPixels*PointerRouter.CameraGestureSlopPixels;
            return;
        }
        if(!pair)return;
        float next=Distance();
        if(_distance>1&&next>1)PinchLogRatio+=MathF.Log(next/_distance);
        if(_contacts.Count==2)
        {
            var a=_contacts[_a];var b=_contacts[_b];
            var motion=MobileRoamingMulti91.Between(new(oldA.X,oldA.Y),new(oldB.X,oldB.Y),new(a.X,a.Y),new(b.X,b.Y),_viewport);
            RoamingDeltaY91+=motion.DeltaY;RoamingTwist91+=motion.NativeTwist;RoamingSpanLog91+=MathF.Log(motion.SpanRatio);
        }
        _distance=next;UpdateMidpoint();
    }
    private void Rebase()
    {
        _a=_b=-1;
        foreach(int id in _contacts.Keys){if(_a<0)_a=id;else if(_b<0){_b=id;break;}}
        _distance=_b<0?0:Distance();UpdateMidpoint();DragX=DragY=0;
        if(_contacts.Count>0){NormalizedDragX91=NormalizedDragY91=0;_travelX=_travelY=0;SingleDragged=false;}
        // Count changes rebase, never turn a lift/replacement into a jump or tap.
        // Keep already-consumed two-contact final-Up motion for this frame.
    }
    private float Distance()
    {var a=_contacts[_a];var b=_contacts[_b];return MathF.Sqrt((a.X-b.X)*(a.X-b.X)+(a.Y-b.Y)*(a.Y-b.Y));}
    private void UpdateMidpoint()
    {
        if(_a<0)return;
        var a=_contacts[_a];var b=_b<0?a:_contacts[_b];MidpointX=(a.X+b.X)*.5f;MidpointY=(a.Y+b.Y)*.5f;
    }
}
