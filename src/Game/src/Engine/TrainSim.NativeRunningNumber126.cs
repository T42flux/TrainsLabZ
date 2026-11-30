namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    private readonly NativeRunningNumberOwners129<TrainVehicle> nativeRunningNumbers126=new();
    private bool CurrentRunningNumberVehicle126(TrainVehicle car)
        =>NativeWorld is not null&&NativeWorld.MovementWorldOrder.Any(v=>ReferenceEquals(v,car));
    /// <summary>Recovered getter for an explicitly known source value. False
    /// means unavailable, NOT an original empty historical running number.</summary>
    public bool TryGetNativeRunningNumber126(TrainVehicle car,out string? number)
    {
        number=null;
        return nativeRunningNumbers126.TryReadCurrent(car,NativeWorld?.MovementWorldOrder,out number);
    }
    /// <summary>The source argument extractor supplies bytes, not a display
    /// Name or an inferred number. This adapter retains the actual current
    /// vehicle permission owner used by the other registered native setters.</summary>
    public NativeRunningNumber126.SetResult SetExtractedNativeRunningNumber126(TrainVehicle car,ReadOnlyMemory<byte>? sourceBytes)
    {
        if(!CurrentRunningNumberVehicle126(car))throw new InvalidDataException("RunningNumber receiver is not a current canonical native vehicle.");
        var permission=VehiclePermission(car);
        bool existing=nativeRunningNumbers126.TryGet(car,out var owner);owner??=new();
        var result=owner.SetExtracted(sourceBytes,permission.Active,permission.Authorised);
        if(!existing&&result==NativeRunningNumber126.SetResult.Applied)nativeRunningNumbers126.Add(car,owner);
        return result;
    }
    internal NativeQuickDriveAdmissionStep PrepareRunningNumberConstructor129(NativeQuickDrivePlacementPlan plan)
    {
        var cars=plan.Train.Vehicles.ToArray();
        if(cars.Any(c=>nativeRunningNumbers126.TryGet(c,out _)))throw new InvalidDataException("Constructor value already belongs to an existing car.");
        // Original fresh factory construction is known empty. A captured-route
        // descriptor currently lacks its source running-number field, so that
        // later unconverted descriptor load remains explicitly unknown.
        var proposed=cars.ToDictionary(c=>c,c=>plan.Origin.Route is null?NativeRunningNumber126.FromOriginalConstructor():new NativeRunningNumber126());
        return new(()=>{foreach(var c in cars)nativeRunningNumbers126.Add(c,proposed[c]);},()=>{foreach(var c in cars){if(nativeRunningNumbers126.TryGet(c,out var current)&&!ReferenceEquals(current,proposed[c]))throw new InvalidDataException("Foreign owner appeared during constructor rollback.");nativeRunningNumbers126.Remove(c);}});
    }
    internal NativeRunningNumber126.SetResult SetRunningNumberRequest129(TrainVehicle car,System.Text.Json.JsonElement? value)
    {
        if(!CurrentRunningNumberVehicle126(car))throw new InvalidDataException("RunningNumber receiver is not current.");
        var p=VehiclePermission(car);bool existing=nativeRunningNumbers126.TryGet(car,out var owner);owner??=new();
        var result=owner.SetRequest(value,p.Active,p.Authorised);
        if(!existing&&result==NativeRunningNumber126.SetResult.Applied)nativeRunningNumbers126.Add(car,owner);
        return result;
    }
    /// <summary>Present original native archive field, not a script setter.
    /// Caller supplies the field from an admitted source record (or declares an
    /// original-format fixture). Parse/clone completes before owner publication.</summary>
    public void ImportOriginalRunningNumberField129(TrainVehicle car,ReadOnlyMemory<byte> field)
    {
        if(!CurrentRunningNumberVehicle126(car))throw new InvalidDataException("Archive receiver is not a current canonical native vehicle.");
        var proposed=new NativeRunningNumber126();proposed.LoadOriginalArchiveField(field.Span,out int consumed);
        if(consumed!=field.Length)throw new InvalidDataException("RunningNumber archive field has unexpected trailing record bytes.");
        nativeRunningNumbers126.Restore(car,proposed.Capture());
    }
    private NativeRunningNumber126.Snapshot? CaptureNativeRunningNumber126(TrainVehicle car)
        =>nativeRunningNumbers126.Capture(car);
    private void RestoreNativeRunningNumber126(TrainVehicle car,NativeRunningNumber126.Snapshot? saved)
    {
        nativeRunningNumbers126.Restore(car,saved);
    }
}
