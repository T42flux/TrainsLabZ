namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private readonly NativeDriverOrderScroll _driverOrderMotion=new();
    private float _driverOrderMotionPublished;
    private double _driverOrderMotionClock=double.NaN;
    private int _driverOrderMotionFrame=-1;
    private DriverAssignment? _driverOrderMotionOwner;
    private bool _driverOrderMotionReplayEnabled;
    private readonly List<object> _driverOrderMotionReplay=new();
    private int _driverOrderMotionRequestSerial;
    private readonly Dictionary<int,(float X,float Width)> _driverOrderDrawnChips=new();
    private string? _driverAlertDrawnIdentity;
    private (float X,float Y,float W,float H)? _driverAlertDrawnRect;
    private float DriverOrderScrollPixels=>_driverOrderMotion.Offset*DriverDp;

    private void RequestDriverOrderScroll(int kind,string phase)
    {
        float offset=_driverOrderMotion.Offset,residual=_driverOrderMotion.Residual;
        _driverOrderMotion.Press(kind);_driverOrderMotionRequestSerial++;
        if(_driverOrderMotionReplayEnabled)_driverOrderMotionReplay.Add(new{
            phase="press",caller=phase,kind,offset,residual,
            afterOffset=_driverOrderMotion.Offset,afterResidual=_driverOrderMotion.Residual});
    }

    private void ObserveDriverOrderScrollReset()
    {
        DriverAssignment? owner=ActiveUiDriver();
        if(!ReferenceEquals(owner,_driverOrderMotionOwner))
        {
            _driverOrderMotionOwner=owner;_driverOrdersScroll=0;
            ResetDriverOrderScroll();
        }
        else if(_driverOrdersScroll!=_driverOrderMotionPublished)
        {
            // Existing train/assignment/save owners explicitly reset the legacy
            // published pixel field. Preserve those resets without ticking time.
            float offset=_driverOrderMotion.Offset,residual=_driverOrderMotion.Residual;
            _driverOrderMotion.Reset(_driverOrdersScroll/DriverDp);
            if(_driverOrderMotionReplayEnabled)_driverOrderMotionReplay.Add(new{
                phase="published-owner-reset",offset,residual,
                afterOffset=_driverOrderMotion.Offset,afterResidual=_driverOrderMotion.Residual});
            _driverOrderMotionPublished=_driverOrdersScroll;
        }
    }
    private void ResetDriverOrderScroll()
    {
        float offset=_driverOrderMotion.Offset,residual=_driverOrderMotion.Residual;
        _driverOrderMotion.Reset();_driverOrdersScroll=_driverOrderMotionPublished=0;
        if(_driverOrderMotionReplayEnabled)_driverOrderMotionReplay.Add(new{
            phase="owner-reset",offset,residual,afterOffset=0f,afterResidual=0f});
        _driverOrderMotionClock=_shellWall.Elapsed.TotalSeconds;
    }
    private void CommitDriverOrderScroll(float w,float h)
    {
        // Extra reference FBOs observe the native-unit pose at their own scale.
        // Input/layout queries and repeated draws in one real frame cannot tick.
        if(_shellReferenceSize is not null||_driverOrderMotionFrame==(int)_debugTotalFrames)return;
        ObserveDriverOrderScrollReset();
        double clock=_shellWall.Elapsed.TotalSeconds;
        float dt=double.IsNaN(_driverOrderMotionClock)?0:(float)Math.Max(0,clock-_driverOrderMotionClock);
        _driverOrderMotionClock=clock;_driverOrderMotionFrame=(int)_debugTotalFrames;
        if(!DriverHudVisible||DriverOrderItems().Count==0)ResetDriverOrderScroll();
        else
        {
            // PC wall time between real paints adapts the original UI-delta
            // scalar. This does not claim the original phone's producer cadence.
            // Whole6656c0 hit observation requests again for kind1/2. Its
            // Android caller cadence is unproved; this PC adapter observes the
            // same enabled, still-held arrow once per actual paint only.
            if(UiPointerDown&&_uiPressActivatedControl==_uiPressedControl&&
               _uiPressedControl is "hud-orders" or "hud-orders-right"&&
               UiControlAt(UiPointer) is {Enabled:true} held&&held.Id==_uiPressedControl)
                RequestDriverOrderScroll(held.Id=="hud-orders"?1:2,"pc-held-paint");
            float offset=_driverOrderMotion.Offset,residual=_driverOrderMotion.Residual;
            _driverOrderMotion.Advance(dt);
            if(_driverOrderMotionReplayEnabled)_driverOrderMotionReplay.Add(new{
                phase="travel",dt,offset,residual,
                afterOffset=_driverOrderMotion.Offset,afterResidual=_driverOrderMotion.Residual});
            offset=_driverOrderMotion.Offset;residual=_driverOrderMotion.Residual;
            float maximum=DriverOrdersMaxScroll(DriverOrdersViewportWidth(w,h))/DriverDp;
            _driverOrderMotion.Bound(maximum);
            if(_driverOrderMotionReplayEnabled)_driverOrderMotionReplay.Add(new{
                phase="viewport-bound",maximum,offset,residual,
                afterOffset=_driverOrderMotion.Offset,afterResidual=_driverOrderMotion.Residual});
            _driverOrdersScroll=_driverOrderMotionPublished=DriverOrderScrollPixels;
        }
        if(_shellControls.Any(c=>c.Id=="hud-orders"))
        {
            // Refresh only current input owners; backdrop/modal controls cannot
            // become active through a paint. The same pose now supplies hits.
            _shellControls.RemoveAll(c=>c.Id=="hud-queue"||c.Id.StartsWith("hud-queue-command-")||c.Id.StartsWith("hud-queue-marker-"));
            LayoutDriverOrderContents(w,h);
        }
    }
}
