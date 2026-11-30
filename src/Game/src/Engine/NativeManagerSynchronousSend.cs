namespace TrainzLab.Engine;

/// <summary>0x8f9dc8 synchronous receiver selection. This never posts to a queue
/// or advances a scheduler. Registered receiver calls must finish their owning
/// synchronous work before returning; compiled run-to-yield is a VM boundary.</summary>
public sealed class NativeManagerSynchronousSend
{
    public sealed class Receiver
    {
        public required uint Identity { get; init; }
        public uint Flags { get; set; }
        public Receiver? Next { get; set; }
        public required Action<NativePostedMessages.Token> Invoke { get; init; }
    }
    public sealed class Services
    {
        public required Func<byte> SniffEnabled { get; init; }
        public required Action<NativePostedMessages.Token> Sniff { get; init; }
        public required Func<(ushort Major,ushort Minor)> RetirementMessage { get; init; }
        public required Func<Receiver?> First { get; init; }
        public required Func<Receiver?> End { get; init; }
        public required Func<uint,Receiver?> Find { get; init; }
        // The actual registration graph owns collection order and temporary
        // subscription lifetimes. Null means no major entry, not empty success.
        public required Func<ushort,SubscriptionLease?> Subscriptions { get; init; }
        public required Action<Receiver> Retire { get; init; }
    }
    public sealed class SubscriptionLease(IReadOnlyList<Receiver> receivers,IDisposable ownership) : IDisposable
    {
        public IReadOnlyList<Receiver> Receivers { get; }=receivers;
        public void Dispose()=>ownership.Dispose();
    }
    private readonly Services services;
    public NativeManagerSynchronousSend(Services services)=>this.services=services;

    public int Send(NativePostedMessages.Token token)
    {
        if(services.SniffEnabled()!=0)services.Sniff(token);
        var message=token.Value;var retirement=services.RetirementMessage();
        if(message.MajorCode==retirement.Major&&message.MinorCode==retirement.Minor)
        {
            if(message.Destination==0)
            {
                for(var current=services.First();!ReferenceEquals(current,services.End());current=current!.Next)
                {
                    if(current is null)throw new InvalidDataException("Broken native receiver chain.");
                    if((current.Flags&2)!=0)services.Retire(current);
                }
            }
            else if(services.Find(message.Destination) is { } current&&(current.Flags&2)!=0)
                services.Retire(current);
            return 0;
        }
        using var lease=message.MajorCode>=100?services.Subscriptions(message.MajorCode):null;
        IReadOnlyList<Receiver>? subscriptions=lease?.Receivers;
        if(message.MajorCode>=100)
        {
            if(subscriptions is null)return 0;
        }
        int invoked=0;
        if(message.Destination==0)
        {
            if(message.MajorCode<100)
            {
                for(var current=services.First();!ReferenceEquals(current,services.End());current=current!.Next)
                {
                    if(current is null)throw new InvalidDataException("Broken native receiver chain.");
                    current.Invoke(token);invoked++;
                }
            }
            else
                foreach(var current in subscriptions!)
                    if((current.Flags&1)==0){current.Invoke(token);invoked++;}
        }
        else if(services.Find(message.Destination) is { } target)
        {
            if(message.MajorCode<100){target.Invoke(token);invoked++;}
            else
            {
                // Native selected-subscription lookup returns its receiver;
                // membership is by actual owner identity, never name equality.
                var selected=subscriptions!.FirstOrDefault(r=>ReferenceEquals(r,target));
                if(selected is not null&&(selected.Flags&1)==0){selected.Invoke(token);invoked++;}
            }
        }
        return invoked;
    }
}
