namespace TrainzLab.Engine;

/// <summary>Port view-policy adapter: the genuine selected interior replaces its
/// vehicle's exterior body render group, not its source geometry/physics owner.
/// This is not a recovered native per-submodel visibility law. Original cab-owned
/// bonnet/controls are in the separate complete cab pass and remain untouched.</summary>
public static class CabExteriorViewPolicy89
{
    public static bool Exclude(CabInterior? cab,int sourceConsist,int sourceVehicle,ConsistDraw draw)
    {
        if(cab is not{Visible:true}||sourceConsist<0||sourceVehicle<0||
            cab.HostConsistIndex!=sourceConsist||cab.HostVehicleIndex!=sourceVehicle)return false;
        // Only the existing typed source body group is replaced. Unknown/custom
        // roles, explicitly named attachments and bogies retain their old draw.
        // Keep the prior named-window rule, now scoped to this physical vehicle.
        if(draw.IsBogey)return false;
        return string.Equals(draw.Name,"body",StringComparison.OrdinalIgnoreCase)||
            CabInterior.IsHostWindowGlass(draw.Material);
    }
}
