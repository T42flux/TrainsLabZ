namespace TrainzLab.Engine;

/// <summary>The two optional specification-mask owner receivers at vehicle +0xbc0/+0xbc4.
///
/// Native receiver 0x51fc20 (decoded):
///
/// <code>
/// void FUN_0052fc20(int vehicle, uint mask) {
///   if (vehicle[0xbc0]) call(vehicle[0xbc0], 0, mask &amp; 1);
///   if (vehicle[0xbc4]) call(vehicle[0xbc4], 0, (mask &amp; 3) &gt;&gt; 1);
/// }
/// </code>
///
/// So the chain's per-vehicle FirstMaskReceiver/SecondMaskReceiver members are the optional
/// owner objects stored on the car - not two callbacks the manager invents. The manager's
/// PublishMask asks each for its receiver and invokes it only when present.
///
/// The captured original settles the default: all 81 cars in the live capture have
/// +0xbc0 = +0xbc4 = 0, so in normal gameplay both owners are absent and the receiver is a
/// no-op - the port's null getters reproduce the captured state rather than substituting a
/// callback. Setting an owner is a property of the car; this class owns the two slots and
/// never produces a receiver by itself.</summary>
public sealed class NativeVehicleSpecificationMaskOwners
{
    private Action<uint,uint>? first;
    private Action<uint,uint>? second;

    /// <summary>The +0xbc0 owner receiver, or null when the car has no such owner (the
    /// captured state).</summary>
    public Action<uint,uint>? First => first;

    /// <summary>The +0xbc4 owner receiver, or null when absent (the captured state).</summary>
    public Action<uint,uint>? Second => second;

    /// <summary>Bind the +0xbc0 owner (the car's owning service does this).</summary>
    public void SetFirst(Action<uint,uint>? receiver) => first = receiver;

    /// <summary>Bind the +0xbc4 owner.</summary>
    public void SetSecond(Action<uint,uint>? receiver) => second = receiver;
}
