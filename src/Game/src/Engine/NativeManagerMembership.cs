namespace TrainzLab.Engine;

/// <summary>Original 0x522474 manager selection and 0x5223a0 connected-member
/// traversal. The membership receiver is synchronous and may change the physical
/// graph, so each next endpoint is reloaded after that receiver returns.</summary>
public static class NativeManagerMembership
{
    public enum Entry { Automatic, Front, Rear, ExcludingPeer }

    public sealed class Services<TVehicle,TManager>
        where TVehicle:class where TManager:class
    {
        public required Func<TVehicle,TManager?> Manager { get; init; }
        public required Func<TManager?,int> Priority { get; init; }
        public required Func<TVehicle,TVehicle?> Front { get; init; }
        public required Func<TVehicle,TVehicle?> Rear { get; init; }
        public required Func<TVehicle,byte> FrontConnected { get; init; }
        public required Func<TVehicle,byte> RearConnected { get; init; }
        /// <summary>Complete admitted 0x51fc78 receiver, including removal,
        /// publication, registration and synchronous owner-change notifications.</summary>
        public required Action<TVehicle,TManager?> Rebind { get; init; }
    }

    public static void Transfer<TVehicle,TManager>(TVehicle? vehicle,TManager? destination,
        Entry entry,TVehicle? previous,Services<TVehicle,TManager> services)
        where TVehicle:class where TManager:class
    {
        while(vehicle is not null)
        {
            services.Rebind(vehicle,destination);
            TVehicle? next;
            if(entry==Entry.Front)next=services.Front(vehicle);
            else if(entry==Entry.Rear)next=services.Rear(vehicle);
            else if(entry==Entry.Automatic)
            {
                next=services.Front(vehicle);
                if(next is null)next=services.Rear(vehicle);
                else if(services.Rear(vehicle) is not null)return;
            }
            else
            {
                var front=services.Front(vehicle);
                var rear=services.Rear(vehicle);
                if(ReferenceEquals(front,rear))return;
                next=ReferenceEquals(previous,front)?rear:front;
            }
            if(next is null)return;
            bool frontSide=ReferenceEquals(next,services.Front(vehicle));
            if((frontSide?services.FrontConnected(vehicle):services.RearConnected(vehicle))==0)return;
            previous=vehicle;vehicle=next;entry=Entry.ExcludingPeer;
        }
    }

    public static void Merge<TVehicle,TManager>(TVehicle owner,TVehicle peer,
        Services<TVehicle,TManager> services)
        where TVehicle:class where TManager:class
    {
        if(ReferenceEquals(services.Manager(peer),services.Manager(owner)))return;
        int ownPriority=services.Priority(services.Manager(owner));
        int peerPriority=services.Priority(services.Manager(peer));
        // A tie retains the first argument's manager. Reload its identity after
        // priority callbacks, matching the original receiver's second lookup.
        if(peerPriority<=ownPriority)
            Transfer(peer,services.Manager(owner),Entry.ExcludingPeer,owner,services);
        else
            Transfer(owner,services.Manager(peer),Entry.ExcludingPeer,peer,services);
    }
}
