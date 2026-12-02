namespace TrainzLab.Engine;

/// <summary>Camera-only save admission. Native3cd710 minimum is0x3e051eb8
/// radians; native35a8f8 uses0x3c8efa35 radians/degree. No staged wheel dependency.</summary>
public static class CameraSaveAdmission137
{
    public static float MinimumCabDegrees=>System.BitConverter.UInt32BitsToSingle(0x3e051eb8)/
        System.BitConverter.UInt32BitsToSingle(0x3c8efa35);
    public static bool IsInteriorMode(string mode)=>mode is "Internal View" or "Cab interior view";
    public static string UnderlyingMode(SnapshotUi ui)=>ui.CameraMode=="Map view"
        ?ui.MapCameraModeBeforeOverlay??ui.CameraMode:ui.CameraMode;

    public static void ValidateMapOwner(SnapshotUi ui)
    {
        if(ui.MapCameraModeBeforeOverlay is not {} mode)return; // historical absence
        if(ui.CameraMode!="Map view"||mode is not("Internal View" or "Cab interior view" or
            "Chase view" or "Lineside view" or "Free roaming view"))
            throw new System.IO.InvalidDataException("Invalid saved Map underlying camera owner.");
    }

    // Mirrors the actual target selection in UpdateInteriorCamera and
    // SelectedNativeRouteCameraVehicle/QuickDriveRouteDriver. The candidate's
    // source KUID/geometry/physical membership and native records are validated
    // by the unchanged normal pipeline; this method never admits a new car.
    public static bool InteriorOwnerMatches(SnapshotUi ui,System.Collections.Generic.IReadOnlyList<Train> trains,
        System.Collections.Generic.IEnumerable<SnapshotNativeClone>? clones,
        System.Collections.Generic.IEnumerable<DriverAssignment> drivers,
        System.Collections.Generic.IEnumerable<SnapshotNativeTrain>? nativeTrains)
    {
        if(ui.InteriorLook is not {} look)return false;
        var cars=trains.SelectMany(t=>t.Vehicles).Where(v=>v.SourceKey==look.Vehicle).ToArray();
        if(cars.Length!=1)return false;
        var owners=(clones??System.Array.Empty<SnapshotNativeClone>())
            .Where(c=>!c.Retired&&c.Members.Contains(look.Vehicle)).ToArray();
        if(owners.Length>0)
        {
            if(owners.Length!=1)return false;
            var members=owners[0].Members;
            var driver=drivers.FirstOrDefault(d=>d.SourceVmOwned&&d.VehicleKey is {} key&&members.Contains(key));
            string? target=driver?.VehicleKey??members.FirstOrDefault();
            return target==look.Vehicle;
        }
        if(ui.ConsistIndex<0||ui.ConsistIndex>=trains.Count)return false;
        var train=trains[ui.ConsistIndex];
        if(nativeTrains is not null)
        {
            // The detached candidate still has its pre-composition roster.
            // After native restore FrontVehicleIndex is0 (NativeReadbackOwnsPose),
            // over the saved native manager's CURRENT member order, not over
            // the pre-split scaffold or its direction-dependent legacy order.
            var nativeOwners=nativeTrains.Where(t=>t.ConsistIndex==ui.ConsistIndex&&!t.Consumed).ToArray();
            if(nativeOwners.Length!=1)return false;
            var members=nativeOwners[0].Members;
            string? nativeTarget=members.FirstOrDefault(key=>key==train.Driver?.VehicleKey)??members.FirstOrDefault();
            return nativeTarget==look.Vehicle;
        }
        var lead=train.Vehicles.FirstOrDefault(v=>v.SourceKey==train.Driver?.VehicleKey)??
            (train.Vehicles.Count>0?train.Vehicles[System.Math.Clamp(train.FrontVehicleIndex,0,train.Vehicles.Count-1)]:null);
        return lead?.SourceKey==look.Vehicle;
    }

    internal static bool HasAdmittedInterior98(TrainVehicle vehicle, TrainzLab.Assets.CabCatalogueSet? cabs)
        => cabs?.RenderAttachments is not null &&
            cabs.CatalogueFor(cabs.InteriorFor(vehicle.Name, vehicle.Spec.Traincar)) is not null;

    public static float MinimumFov(SnapshotUi ui,bool exactInteriorOwner)=>
        IsInteriorMode(UnderlyingMode(ui))&&ui.InteriorLook is {Version:1} look&&
        float.IsFinite(look.Yaw)&&float.IsFinite(look.Pitch)&&exactInteriorOwner?MinimumCabDegrees:30f;
}
