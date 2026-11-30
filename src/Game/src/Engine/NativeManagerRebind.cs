namespace TrainzLab.Engine;

/// <summary>Raw publication-node storage consumed by 0x1b26f4. The three words
/// are not reinterpreted as throttle/brake controls. Their hierarchy belongs to
/// the loaded actor owner, separately from the car's +0x40c manager link.</summary>
public sealed class NativeManagerPublicationNode
{
    public NativeManagerPublicationNode? Parent { get; set; } // +0xc
    public uint XBits { get; set; } // +0x10
    public uint YBits { get; set; } // +0x14
    public uint ZBits { get; set; } // +0x18
}

public static class NativeManagerPublication
{
    /// <summary>0x1b26f4: resolve the outgoing parent's hook, copy the outgoing
    /// words after the hook returns, then publish the new parent. In particular
    /// neither a same-pointer update nor clearing a parent skips the snapshot.</summary>
    public static void Publish(NativeManagerPublicationNode holder,
        NativeManagerPublicationNode? next,
        Action<NativeManagerPublicationNode,NativeManagerPublicationNode> resolve)
    {
        var outgoing=holder.Parent;
        if(outgoing is not null)
        {
            if(outgoing.Parent is {} parent)resolve(parent,outgoing);
            holder.XBits=outgoing.XBits;holder.YBits=outgoing.YBits;holder.ZBits=outgoing.ZBits;
        }
        holder.Parent=next;
    }
}

/// <summary>Complete 0x51fc78 rebind selection and synchronous receiver order.
/// Remove/add, actor hierarchy, property/registration and loaded subscription
/// effects remain mandatory owning services, not empty defaults.</summary>
public static class NativeManagerRebind
{
    public sealed class Permission
    {
        public uint Active { get; set; } // +4
        public byte Unrestricted { get; set; } // +c
    }

    public enum Result { Unchanged, Denied, Published }

    public sealed class Services<TVehicle,TManager,TProperty>
        where TVehicle:class where TManager:class where TProperty:class
    {
        public required Func<TVehicle,TManager?> Manager { get; init; }
        public required Func<TVehicle,Permission?> PermissionOwner { get; init; }
        public required Action<TManager,TVehicle,Permission?> Remove { get; init; }
        public required Action<TVehicle,TManager?> PublishLink { get; init; }
        public required Action<TManager,TVehicle,Permission?> Add { get; init; }
        public required Func<TVehicle,NativeManagerPublicationNode> Holder { get; init; }
        public required Func<TManager,NativeManagerPublicationNode> PublicationOwner { get; init; }
        public required Action<NativeManagerPublicationNode,NativeManagerPublicationNode> ResolvePublication { get; init; }
        // The accessor and virtual property getter are called again after the
        // first result admits binding; synchronous callbacks may replace them.
        public required Func<TVehicle,TProperty?> PropertyOwner { get; init; }
        public required Action<TProperty?,TVehicle,TManager> BindProperty { get; init; }
        public required Func<TVehicle,bool> HasRegistrations { get; init; }
        public required Action<TVehicle> NotifyRegistrations { get; init; }
        /// <summary>Loaded subscription collection, retained old/new manager
        /// references and the 0x90f008 receiver. It checks the actual collection
        /// admission and owns its leases through completion or failure.</summary>
        public required Action<TVehicle,TManager?,TManager?> NotifyBothIfSubscribed { get; init; }
    }

    public static bool Allows(Permission? owner,Permission? context)
        =>owner is null||owner.Active==0||owner.Unrestricted!=0||ReferenceEquals(owner,context);

    public static Result Apply<TVehicle,TManager,TProperty>(TVehicle vehicle,
        TManager? destination,Permission? context,Services<TVehicle,TManager,TProperty> services)
        where TVehicle:class where TManager:class where TProperty:class
    {
        var current=services.Manager(vehicle);
        if(ReferenceEquals(current,destination))return Result.Unchanged;
        if(!Allows(services.PermissionOwner(vehicle),context))return Result.Denied;
        if(current is not null)services.Remove(current,vehicle,context);
        // Rebind's guard and the add/remove receivers have different permission
        // getters. Do not collapse them or infer helper admission from this guard.
        services.PublishLink(vehicle,destination);
        if(destination is not null)services.Add(destination,vehicle,context);
        NativeManagerPublication.Publish(services.Holder(vehicle),
            destination is null?null:services.PublicationOwner(destination),services.ResolvePublication);
        if(services.PropertyOwner(vehicle) is not null&&destination is not null)
            services.BindProperty(services.PropertyOwner(vehicle),vehicle,destination);
        if(services.HasRegistrations(vehicle))services.NotifyRegistrations(vehicle);
        services.NotifyBothIfSubscribed(vehicle,current,destination);
        return Result.Published;
    }

    /// <summary>Supply the recovered rebind to the existing transfer/merge
    /// receiver without replacing member order, peer reloads or loaded priority.</summary>
    public static NativeManagerMembership.Services<TVehicle,TManager> Membership<TVehicle,TManager,TProperty>(
        Services<TVehicle,TManager,TProperty> rebind,Permission? context,
        Func<TManager?,int> priority,Func<TVehicle,TVehicle?> front,Func<TVehicle,TVehicle?> rear,
        Func<TVehicle,byte> frontConnected,Func<TVehicle,byte> rearConnected)
        where TVehicle:class where TManager:class where TProperty:class
        =>new()
        {
            Manager=rebind.Manager,Priority=priority,Front=front,Rear=rear,
            FrontConnected=frontConnected,RearConnected=rearConnected,
            Rebind=(vehicle,destination)=>Apply(vehicle,destination,context,rebind)
        };
}
