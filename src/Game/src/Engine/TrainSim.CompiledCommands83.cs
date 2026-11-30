namespace TrainzLab.Engine;

/// <summary>M3.2 compiled coupler-message posting seam. When the compiled command opt-in
/// (<c>TRAINZLAB_COMPILED_COMMANDS</c>) is active, the decoded contact/breakage feedback
/// messages post through the single <see cref="CouplerCapabilityOwner83"/> on the M1.1
/// ordered/acked typed queue; with the default OFF path every decoded
/// <c>VehicleMessageEndpoint</c> send remains untouched. This removes the second capability
/// owner (coupling audit D8) only on the opt-in path.</summary>
public sealed partial class TrainSim
{
    private CouplerCapabilityOwner83? compiledCouplerOwner83;

    internal bool CompiledCouplerPostsRequested => CompiledCommandRuntime83.Requested;

    private CouplerCapabilityOwner83? CompiledCouplerOwner()
    {
        if (!CompiledCommandRuntime83.Requested) return null;
        if (compiledCouplerOwner83 is not null) return compiledCouplerOwner83;
        compiledCouplerOwner83 = new CouplerCapabilityOwner83(CompiledCouplerPost);
        return compiledCouplerOwner83;
    }

    private bool CompiledCouplerPost(uint source, uint destination, string major,
        string minor, uint rawDelay)
        => SourcePostedRouter is { } router &&
           router.Post(source, destination, major, minor, rawDelay);

    internal bool TryCompiledVehicleEvent(TrainVehicle car, string minor,
        uint destination = 0)
    {
        CouplerCapabilityOwner83? owner = CompiledCouplerOwner();
        if (owner is null) return false;
        owner.PostEvent(car.NativeIdentity, minor, destination);
        return true;
    }

    internal bool TryCompiledVehiclePair(TrainVehicle a, TrainVehicle b, string minor)
    {
        CouplerCapabilityOwner83? owner = CompiledCouplerOwner();
        if (owner is null) return false;
        owner.PostPair(a.NativeIdentity, b.NativeIdentity, minor);
        return true;
    }
}
