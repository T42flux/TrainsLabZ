namespace TrainzLab.Engine;

/// <summary>Ordered desktop transport for original context+74/object+3ac/
/// classified+39c notifications. The physical publisher owns the event order;
/// this queue neither executes scripts nor advances a clock. It is separate
/// from the original native continuation and from posted GS messages.</summary>
public sealed class NativeSignalQueryPublications83
{
    public sealed record Event(ulong Seq,string Kind,uint Identity,bool Retiring=false);
    public sealed record Snapshot(int Version,ulong Sequence,ulong Acknowledged,Event[] Pending);
    public sealed record Envelope(ulong Sequence,ulong Acknowledged,Event[] Events);
    private readonly Queue<Event> pending=new();
    private ulong sequence,acknowledged;
    private int lastResponseRequest;
    public ulong Sequence=>sequence;
    public ulong Acknowledged=>acknowledged;
    public int PendingCount=>pending.Count;

    /// <summary>Validate an entire publication group before changing the queue.
    /// Equal old/new context notifications deliberately remain separate events.</summary>
    public void Publish(IEnumerable<(string Kind,uint Identity)> publications)
    {
        ArgumentNullException.ThrowIfNull(publications);
        var rows=publications.ToArray();
        if((ulong)rows.LongLength>ulong.MaxValue-sequence)
            throw new InvalidDataException("Source query publication sequence exhausted.");
        foreach(var row in rows)ValidateEvent(new(0,row.Kind,row.Identity));
        foreach(var row in rows)pending.Enqueue(new(++sequence,row.Kind,row.Identity));
    }
    public void Acknowledge(ulong through)
    {
        if(through<acknowledged||through>sequence)
            throw new InvalidDataException("Invalid source query publication acknowledgement.");
        while(pending.TryPeek(out var e)&&e.Seq<=through)pending.Dequeue();
        acknowledged=through;
    }
    /// <summary>A synchronous signal batch can finish before Poll consumes an
    /// older asynchronous frame reply. That known older reply cannot rewind
    /// the durable watermark. A newer request claiming a rewind still refuses.</summary>
    public bool AcknowledgeResponse(int request,ulong through)
    {
        if(request<=0||through>sequence)
            throw new InvalidDataException("Invalid source query acknowledgement request.");
        if(request<lastResponseRequest)
        {
            if(through>acknowledged)throw new InvalidDataException("Older source query reply claims a future acknowledgement.");
            return false;
        }
        Acknowledge(through);lastResponseRequest=request;return true;
    }
    public Snapshot Capture()=>new(1,sequence,acknowledged,pending.ToArray());
    public Envelope CaptureEnvelope()=>new(sequence,acknowledged,pending.ToArray());
    /// <summary>Rollback for the caller's exclusive, no-frame/no-script native
    /// roster transaction. A committed transport response makes rollback
    /// invalid; it may never rewind a VM-observed prefix or its reply fence.
    /// Discard the returned action when the owning transaction commits.</summary>
    internal Action PrepareUnobservedMutation83()
    {
        var saved=Capture();int response=lastResponseRequest;
        return ()=>
        {
            if(acknowledged!=saved.Acknowledged||lastResponseRequest!=response)
                throw new InvalidOperationException("Source query transaction cannot roll back an observed publication.");
            pending.Clear();foreach(var row in saved.Pending)pending.Enqueue(row);
            sequence=saved.Sequence;acknowledged=saved.Acknowledged;lastResponseRequest=response;
        };
    }
    public static void Validate(Snapshot saved,Func<Event,bool>? ownsTarget=null)
    {
        if(saved is null||saved.Version!=1||saved.Pending is null||saved.Acknowledged>saved.Sequence)
            throw new InvalidDataException("Invalid source query publication continuation.");
        ulong previous=saved.Acknowledged;
        foreach(var e in saved.Pending)
        {
            if(e is null||previous==ulong.MaxValue||e.Seq!=previous+1||e.Seq>saved.Sequence)
                throw new InvalidDataException("Source query publication continuation has a gap or duplicate.");
            ValidateEvent(e);
            if(ownsTarget is not null&&!ownsTarget(e))
                throw new InvalidDataException("Source query publication has no current canonical target.");
            previous=e.Seq;
        }
        if(previous!=saved.Sequence)
            throw new InvalidDataException("Source query publication continuation omits pending events.");
    }
    public void Restore(Snapshot saved,Func<Event,bool>? ownsTarget=null)
    {
        Validate(saved,ownsTarget);
        pending.Clear();foreach(var e in saved.Pending)pending.Enqueue(e);
        sequence=saved.Sequence;acknowledged=saved.Acknowledged;
        lastResponseRequest=0; // Request IDs belong to the new transport session.
    }
    private static void ValidateEvent(Event e)
    {
        if(e.Kind is not("context" or "object" or "classified")||e.Identity is 0 or uint.MaxValue)
            throw new InvalidDataException("Invalid source query publication target.");
        // The wire reserves the original retirement bit. The reached live
        // deletion producer is still being recovered; no producer or saved
        // retirement is invented by this transport implementation.
        if(e.Retiring)throw new NotSupportedException("Original source query retirement publication producer is not yet bound.");
    }
}
