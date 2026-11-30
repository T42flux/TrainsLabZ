namespace TrainzLab.Engine;

/// <summary>Original MeshObject slot14 holder scalar receivers:50019c frame,
///500288 state,4fe69c frame query,500348 speed and500110 direct phase.
/// Timed interpolation scheduling is an explicit owning service. These stores
/// alone do not manufacture a model, visibility or completed update task.</summary>
public sealed class NativeMeshSlotAnimation
{
    public NativeAnimationState? Animation {get;}
    /// <summary>The CPU clock/resource may exist before the actual model's
    /// modifier is admitted. Original500CD0 then has a null holder+C.</summary>
    public bool ModifierAvailable {get;private set;}
    public bool PendingModifierStores {get;internal set;}
    private NativeAnimationState? Available=>ModifierAvailable?Animation:null;
    public uint SpecificationFrameCount {get;}
    public float Speed {get;set;}
    public float Remaining {get;set;}
    public float Slope {get;set;}
    public float FixedFrame {get;set;}
    private readonly Action _requestUpdate;
    public NativeMeshSlotAnimation(NativeAnimationState? animation,uint specificationFrameCount,
        float speed,float fixedFrame,Action requestUpdate,bool modifierAvailable=true)
    {
        Animation=animation;SpecificationFrameCount=specificationFrameCount;
        Speed=speed;FixedFrame=fixedFrame;ModifierAvailable=modifierAvailable;
        _requestUpdate=requestUpdate??throw new ArgumentNullException(nameof(requestUpdate));
    }
    public void SetModifierAvailable(bool value)=>ModifierAvailable=value;
    public float GetFrame()=>FixedFrame<0?Available is {} a?(float)unchecked(a.FrameCount-1)*a.Phase:0:FixedFrame;
    public void ApplyFrame(float frame)
    {
        if(Available is not {} a)return;
        // Source500110 intentionally divides byFrameCount+1, unlike the
        // ordinary normalized phase interpolation's FrameCount-1 multiplier.
        float phase=frame/(float)unchecked(a.FrameCount+1);
        if(phase>1)phase=1;else if(phase<0)phase=0;
        if(a.Phase==phase)return;
        a.Phase=phase;a.Active=1;a.Interpolate();a.PreviousFrame=a.FrameA;
    }
    public void SetFrame(float frame,float duration)
    {
        if(!ModifierAvailable)PendingModifierStores=true;
        if(frame<0)frame=0;
        if(duration<=0)
        { FixedFrame=frame;ApplyFrame(frame);Remaining=0;return; }
        float current=FixedFrame;
        if(current<0)current=FixedFrame=Available is {} a?(float)unchecked(a.FrameCount-1)*a.Phase:0;
        if(frame==current)Remaining=0;
        else{Remaining=duration;Slope=(frame-current)/duration;_requestUpdate();}
    }
    public void SetState(bool enabled)
    {
        float current=GetFrame(),count=(float)SpecificationFrameCount;
        float target=enabled?count:0,duration=Available?.Duration??0;
        if(count<=0)return;
        SetFrame(target,(MathF.Abs(target-current)*duration)/count);
    }
    public void SetRate(float speed)
    {
        if(Available is not {} a)return;
        a.SetFlag(2,speed<0);a.SetRate(speed);
    }
    /// <summary>5008fc wrapper after exact source slot-name resolution.</summary>
    public void SetSpeed(float speed)
    {
        if(!ModifierAvailable)PendingModifierStores=true;
        if(Remaining>0)Remaining=Speed*speed>0?(Remaining*Speed)/speed:0;
        Speed=speed;if(FixedFrame==-1)SetRate(speed);
    }
    /// <summary>Original50ce34 timed-holder arithmetic, before the modifier's
    /// own time/pose update. The owning desktop fixed-frame service supplies
    /// dt; this method does not claim the original scheduler's task lifetime.</summary>
    public void AdvanceTimed(float dt)
    {
        if(!(Remaining>0)||Available is not {} a)return;
        float elapsed=dt<Remaining?dt:Remaining;
        float frame=FixedFrame+elapsed*Slope;
        Remaining-=elapsed;if(frame<0)frame=0;FixedFrame=frame;
        float phase=frame/(float)unchecked(a.FrameCount+1);
        if(phase>1)phase=1;else if(phase<0)phase=0;
        a.SetFlag(2,Slope<0);
        if(a.Phase!=phase){a.Phase=phase;a.Active=1;}
    }
}
