namespace TrainzLab.Engine;

/// <summary>The decoded consist breakage event sink (world 0x42dcb4).
///
/// When the mode-2 coupler-breakage helper breaks an end, the tail runs once per call: it
/// builds the event from the global owner's consist id (the manager's +0x10 identity) and
/// formats "Consist $(CONSIST_ID) has broken couplers", then calls the world vtable slot
/// 0x30 (native0x42dcb4). Its actual captured observer3d56a4 appends DriverMode text;
/// it does not post a GSL message. Mail remains the historical component/fixture
/// adapter for compatibility; DriverMessages is the production UI delivery owner.
/// </summary>
public sealed class NativeConsistBreakageEvent
{
    public NativeMessageRouter Router { get; }
    public NativePostedMessages Mail { get; }
    public NativePostedMessages.Sender Sender { get; }
    public int Posted { get; private set; }
    public string? LastFormatted { get; private set; }
    public int LastEnds { get; private set; }
    public NativeWorldDriverMessages DriverMessages {get;}
    private readonly bool legacyFixtureMail;

    /// <summary>Historical component-fixture sender identity. Neither0x408
    /// nor this Mail endpoint is claimed as the original driver-UI route.</summary>
    public const uint WorldEventIdentity = 0x408;

    public NativeConsistBreakageEvent(uint worldEventIdentity,NativeMessageRouter? router=null,
        NativeWorldDriverMessages? driverMessages=null)
    {
        Router=router??new NativeMessageRouter();
        legacyFixtureMail=driverMessages is null;
        Mail=new NativePostedMessages(Router.Services){Enabled=legacyFixtureMail?(byte)1:(byte)0};
        Sender=new NativePostedMessages.Sender{Identity=worldEventIdentity,Router=Mail};
        DriverMessages=driverMessages??new();
    }

    /// <summary>Queue the original formatting inputs for actual desktop UI
    /// delivery; retain the old Mail post solely for component compatibility.</summary>
    public void Post(uint consistId,string consistName,int ends)
    {
        LastEnds=ends;
        LastFormatted="Consist "+consistId+" has broken couplers";
        DriverMessages.Post("$train_fmt_msg_consist_coupler_breakage",consistId);
        _=consistName; // the formatted event carries the consist id; names are session text
        if(!legacyFixtureMail){Posted++;return;}
        using var token=NativePostedMessages.Create(Sender,"Interface-Event",
            "New-Driver-Message",0,0);
        if(token is null)return;
        NativePostedMessages.Post(Sender,token);
        Posted++;
    }

    /// <summary>Drain the sink router's ready messages (verification surface).</summary>
    public int Drain(Action<NativePostedMessages.Message> consume)
    {
        ArgumentNullException.ThrowIfNull(consume);
        int count=0;
        while(Mail.TryTakeReady(out var token))
        {
            using(token)consume(token!.Value);
            count++;
        }
        return count;
    }
}
