namespace TrainzLab.Engine;

/// <summary>Readback identity of the canonical current MapObject camera target.
/// RecordId is from source_scenery; train/vehicle targets do not construct this
/// value. This is not a second pose/control owner or a hover/expiry state.</summary>
public sealed record NativeMapObjectCameraTarget89(string MapId,uint RecordId);
