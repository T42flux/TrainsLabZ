namespace TrainzLab.Engine;

/// <summary>The decoded membership rebind receiver (native 0x51fc78), in the measured order.
///
/// Same-manager no-op; permission gate (world+0xbc0 with the call context); Remove
/// 0x5759f8; manager-link word (vehicle+0x40c +8 = destination+0xa0, or zero); Add
/// 0x56f668; publication parent 0x1b26f4 on the vehicle interior-camera-target node to
/// destination+0x14; DriverView view bind 0x3d2bdc (sets dv+0x2c0, clears +0x298);
/// DriverScript notify 0x585e44 when vehicle+0x374 is present; subscriptions 0x90f008
/// when +0x210 is present. The execution evidence shows 3 rebinds = 3 removes + 3 adds +
/// 3 publication-parent updates + 3 view binds + 3 subscription notifies.
///
/// All owners are resolved before the first store (fail-before-mutate): the named
/// sub-receivers (publication parent, DriverView bind, DriverScript notify,
/// subscriptions) surface as a named exception instead of an empty callback.
/// </summary>
public sealed class NativeManagerRebindReceiver
{
    public enum Result { Unchanged, Denied, Published }

    public sealed class Services
    {
        public required Func<TrainVehicle,object?> Manager { get; init; }
        public required Func<TrainVehicle,NativeManagerRebind.Permission?> PermissionOwner
            { get; init; }
        public required Action<object, TrainVehicle,NativeManagerRebind.Permission?> Remove
            { get; init; }
        public required Action<TrainVehicle,object?> PublishLink { get; init; }
        public required Action<object,TrainVehicle,NativeManagerRebind.Permission?> Add
            { get; init; }
        public required Action<TrainVehicle,object?> PublishParent { get; init; }
        public required Action<TrainVehicle,object> BindView { get; init; }
        public required Action<TrainVehicle,object?,object?> NotifyDriverScript { get; init; }
        public required Action<TrainVehicle,object?,object?> NotifySubscriptions { get; init; }
        public required Func<TrainVehicle,bool> Subscribed { get; init; }
        /// <summary>Fail-before-mutate preflight: the missing sub-receiver text, or null.</summary>
        public Func<string?>? MissingOwner { get; init; }
    }

    private readonly Services services;
    public NativeManagerRebindReceiver(Services services)=>this.services=services;

    public Result Apply(TrainVehicle vehicle,object? destination,
        NativeManagerRebind.Permission? context)
    {
        ArgumentNullException.ThrowIfNull(vehicle);
        var current=services.Manager(vehicle);
        if(ReferenceEquals(current,destination))return Result.Unchanged;
        if(!NativeManagerRebind.Allows(services.PermissionOwner(vehicle),context))
            return Result.Denied;
        // The named sub-receivers are resolved up front so a missing producer cannot leave a
        // half-rebound member (the native order stores before those receivers run).
        if(services.MissingOwner?.Invoke() is { } missing)
            throw new NotSupportedException(missing);
        if(current is not null)services.Remove(current,vehicle,context);
        services.PublishLink(vehicle,destination);
        if(destination is not null)services.Add(destination,vehicle,context);
        // 0x1b26f4: publication parent on the vehicle interior-camera-target node.
        services.PublishParent(vehicle,destination);
        // 0x3d2bdc: DriverView view bind.
        if(destination is not null)services.BindView(vehicle,destination);
        // 0x585e44: DriverScript notify when the vehicle has one.
        services.NotifyDriverScript(vehicle,destination,current);
        // 0x90f008: loaded subscriptions with retained old/new manager references.
        if(services.Subscribed(vehicle))
            services.NotifySubscriptions(vehicle,current,destination);
        return Result.Published;
    }
}
