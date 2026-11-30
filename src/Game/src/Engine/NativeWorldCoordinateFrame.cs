namespace TrainzLab.Engine;

/// <summary>Original World+4/+6 signed coordinate sectors. Base constructor
///11f904 writes both halfwords zero. Curvature542ee8 obtains this world through
///4feab0(car+8c), rather than using the projected car's sector.</summary>
public sealed class NativeWorldCoordinateFrame
{
    public uint Sector {get;private set;}
    /// <summary>Restore/host frame publication. This does not claim the native
    /// floating-origin/rebase writer itself has been integrated.</summary>
    public void Receiver(uint value)=>Sector=value;
}
