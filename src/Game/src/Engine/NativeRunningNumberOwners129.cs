using System.Runtime.CompilerServices;

namespace TrainzLab.Engine;

/// <summary>Per-physical-object logical value. No SourceKey/index aliasing and
/// no extra strong root for a retired vehicle/model; value holds no key backref.</summary>
public sealed class NativeRunningNumberOwners129<T> where T:class
{
    private readonly ConditionalWeakTable<T,NativeRunningNumber126> values=new();
    public bool TryGet(T car,out NativeRunningNumber126 owner)=>values.TryGetValue(car,out owner!);
    public void Add(T car,NativeRunningNumber126 owner)=>values.Add(car,owner);
    public bool Remove(T car)=>values.Remove(car);
    public bool TryReadCurrent(T car,IEnumerable<T>? current,out string? value)
    {
        value=null;
        return current is not null&&current.Any(c=>ReferenceEquals(c,car))&&values.TryGetValue(car,out var owner)&&owner.TryRead(out value);
    }
    public NativeRunningNumber126.Snapshot? Capture(T car)=>values.TryGetValue(car,out var owner)?owner.Capture():null;
    public void Restore(T car,NativeRunningNumber126.Snapshot? saved)
    {
        // Validate and clone completely before publishing/removing any owner.
        NativeRunningNumber126? proposed=null;
        if(saved is not null){proposed=new();proposed.Restore(saved);}
        values.Remove(car);if(proposed is not null)values.Add(car,proposed);
    }
}
