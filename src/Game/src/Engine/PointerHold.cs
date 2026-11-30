namespace TrainzLab.Engine;

/// <summary>Shared mouse/touch hold timing; release always ends the gesture.</summary>
internal sealed class PointerHold
{
    private float _delay,_elapsed;
    public bool Active { get; private set; }
    public void Begin(bool touch)
    { _delay=touch?.3f:0;_elapsed=0;Active=!touch; }
    public void Update(bool down,float seconds)
    {
        if(!down){Cancel();return;}
        if(float.IsFinite(seconds)&&seconds>0)_elapsed+=seconds;
        Active=_elapsed>=_delay;
    }
    public void Cancel(){Active=false;_elapsed=0;}
}
