namespace TrainzLab.Engine;

/// <summary>Recovered pump clock/promotion/ready ownership. Dispatch and the
/// active-receiver retirement pass remain actual loaded-router services.</summary>
public sealed class NativePostedMessagePump
{
    /// <summary>ELF +0xf26ad8 is global, shared by ALL routers, not per manager.</summary>
    public sealed class ClockAccumulator
    {
        public float Fraction { get; set; }
        public void Advance(NativePostedMessages router,float dt)
        {
            Fraction+=dt;
            if(!(Fraction>BitConverter.UInt32BitsToSingle(0x3a83126f)))return;
            float ticks=Fraction*1000f;
            // No managed guess for out-of-domain ARM float->int conversion.
            if(!float.IsFinite(ticks)||ticks>=2147483648f||ticks< -2147483648f)
                throw new InvalidOperationException("Native router clock conversion outside recovered finite signed domain.");
            router.ClockWord=unchecked(router.ClockWord+(uint)(int)ticks);
            Fraction=0;
        }
    }
    public sealed class Services
    {
        public required Action<NativePostedMessages.Message> Dispatch { get; init; }
        public required Action<float> UpdateAndRetireReceivers { get; init; }
    }
    private readonly NativePostedMessages router;
    private readonly ClockAccumulator clock;
    private readonly Services services;
    public NativePostedMessagePump(NativePostedMessages router,ClockAccumulator clock,Services services)
    { this.router=router;this.clock=clock;this.services=services; }
    /// <summary>Call at 0x43c36c after the fixed-world loop with outer elapsed
    /// world+0x7d4. The owning outer admission gates are the caller's responsibility.</summary>
    public int Pump(float outerElapsed)
    {
        clock.Advance(router,outerElapsed);
        router.PromoteDue();
        int delivered=0;
        while(router.ConsumeReady(services.Dispatch))delivered++;
        services.UpdateAndRetireReceivers(outerElapsed);
        return delivered;
    }
}
