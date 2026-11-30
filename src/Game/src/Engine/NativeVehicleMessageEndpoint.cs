namespace TrainzLab.Engine;

/// <summary>The decoded per-member message endpoint: the sender struct at member+0x218 with
/// the identity at +0x228 and the router at +0x230 (the outer message frame verified by the
/// empty-manager/message-frame decodes). The member's "Coupler breakage" messages are posted
/// through this endpoint, not through the manager's sender: the self message uses the member
/// identity as its destination and the notify message uses destination 0.
/// </summary>
public sealed class NativeVehicleMessageEndpoint
{
    public uint Identity { get; }                 // member+0x228
    public NativeMessageRouter Router { get; private set; }    // member+0x230
    public NativePostedMessages Mail { get; private set; }
    public NativePostedMessages.Sender Sender { get; }
    public int Sent { get; private set; }
    public int Consumed { get; private set; }
    /// <summary>vehicle+0x218 endpoint dispatches (the decoded deferral's member notification
    /// and the retire pass's 0x3a0038 registry dispatch). The exact message content is not
    /// recovered, so the owner counts the dispatch instead of inventing a message.</summary>
    public int Dispatched { get; private set; }

    /// <summary>Dispatch the per-member endpoint (+0x218 equivalent).</summary>
    public void Dispatch() => Dispatched++;

    public NativeVehicleMessageEndpoint(uint identity, NativeMessageRouter? router = null)
    {
        Identity=identity;
        Router=router??new NativeMessageRouter();
        Mail=new NativePostedMessages(Router.Services){Enabled=1};
        Sender=new NativePostedMessages.Sender{Identity=identity,Router=Mail};
    }

    public void BindSourceRouter(NativeMessageRouter owner,NativePostedMessages posted)
    {
        ArgumentNullException.ThrowIfNull(owner);ArgumentNullException.ThrowIfNull(posted);
        if(ReferenceEquals(Mail,posted))return;
        if(Mail.ReadyCount!=0||Mail.DelayedCount!=0)
            throw new InvalidOperationException("A populated vehicle endpoint cannot switch posted-router contexts.");
        Router=owner;Mail=posted;Sender.Router=posted;
    }

    /// <summary>Post one message through the endpoint's own frame (create + post; the created
    /// reference is released by the frame owner after posting, as decoded).</summary>
    public void Send(string major,string minor,uint destination,uint rawDelay=0)
    {
        using var token=NativePostedMessages.Create(Sender,major,minor,destination,rawDelay);
        if(token is null)return;
        NativePostedMessages.Post(Sender,token);
        Sent++;
    }

    /// <summary>Consume the endpoint router's ready messages (verification surface).</summary>
    public int DrainReady(Action<NativePostedMessages.Message> consume)
    {
        ArgumentNullException.ThrowIfNull(consume);
        int count=0;
        while(Mail.TryTakeReady(out var token))
        {
            using(token)consume(token!.Value);
            count++;
        }
        Consumed+=count;
        return count;
    }
}
