namespace TrainzLab.Engine;

/// <summary>member +0x390: the GSOProductQueue-derived product/cargo mass SecondPost adds
/// to the specification frame's tare mass.
///
/// CORRECTION (executed inputs decode): the query is not a time. The 0x1d4 record is a
/// GSOProductQueue (vtable 0xdddf30) whose (ProductSpec*, quantity) entries are summed as
/// quantity * *(float*)(ProductSpec+0x190). Captured 0.0 on 63 cars and 52,030.0 on 18 cars
/// (= 60,500 x 0.86 exactly), and the total mass matches spec+0x2d0 (float tare) + this value.
/// The queue is a per-member derived copy built by native 0x4d0048 from the shared TrainCarSpec
/// (count +0x19c, records +0x1a0); the product-template loader feeding those records is the
/// port's missing producer.</summary>
public sealed class NativeMemberProductMass
{
    public double Value { get; private set; }
    public Action<double> Receiver => value => Value = value;
    public double Read() => Value;
}
