namespace TrainzLab.Engine;

/// <summary>Original 0x543518 split selection. Allocation/copy, loaded
/// special-member queries, rendering registration and deferred manager lifetime
/// are owning receivers, invoked in original order rather than inferred from a
/// stopped application's front/tail list split.</summary>
public static class NativeManagerSplit
{
    public sealed class Services<TVehicle,TManager>
        where TVehicle:class where TManager:class
    {
        public required NativeManagerMembership.Services<TVehicle,TManager> Membership { get; init; }
        public required Func<TManager,TManager> Clone { get; init; } // 0x56e0e8
        public required Func<TVehicle,uint> ObjectFlags { get; init; } // +22c
        public required Func<TVehicle,TVehicle,bool> HasSpecialConnected { get; init; } // 0x522138
        public required Func<TManager,TVehicle?> Anchor { get; init; } // original manager +124
        public required Action<TVehicle,TManager> PublishSplit { get; init; } // 0x842598
        public required Action<TManager> EnqueueDeferred { get; init; } // 0x566638
    }
    public static bool Split<TVehicle,TManager>(TVehicle? owner,TVehicle? peer,bool hasPermission,
        Services<TVehicle,TManager> services)
        where TVehicle:class where TManager:class
    {
        var membership=services.Membership;
        if(owner is null||peer is null||
            (!ReferenceEquals(membership.Front(owner),peer)&&!ReferenceEquals(membership.Rear(owner),peer)))return false;
        var manager=membership.Manager(peer);
        if(manager is null||!ReferenceEquals(manager,membership.Manager(owner)))return false;
        var clone=services.Clone(manager);
        if(hasPermission)Transfer(owner,peer);
        else if((services.ObjectFlags(peer)&0x40000000)!=0||
            (services.ObjectFlags(owner)&0x40000000)!=0||services.HasSpecialConnected(owner,peer))
        {
            // Three original invocations are intentional. The later passes
            // observe changes made by earlier synchronous migration receivers.
            Transfer(peer,owner);Transfer(peer,owner);Transfer(peer,owner);
        }
        else if(services.HasSpecialConnected(peer,owner))Transfer(owner,peer);
        else
        {
            var current=owner;var previous=peer;
            while(current is not null&&!ReferenceEquals(current,services.Anchor(manager)))
            {
                var front=membership.Front(current);var rear=membership.Rear(current);
                var next=ReferenceEquals(front,rear)?null:ReferenceEquals(previous,front)?rear:front;
                previous=current;current=next;
            }
            if(current is null)Transfer(owner,peer);else Transfer(peer,owner);
        }
        services.PublishSplit(peer,clone);
        services.EnqueueDeferred(clone);
        return true;

        void Transfer(TVehicle start,TVehicle previous)
            =>NativeManagerMembership.Transfer(start,clone,NativeManagerMembership.Entry.ExcludingPeer,previous,membership);
    }
}
