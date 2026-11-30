using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Detached camera-only validation. Never adopts a world, reads a live
/// owner, drains a VM, initializes GPU Map data or grants view readiness.</summary>
internal static class ContinuousMapSaveAdmission93
{
    internal sealed class Prepared
    {
        private readonly ContinuousMapSnapshot93 _metadata;
        private readonly NativeRoamingCamera.Snapshot _native;
        private readonly string _fingerprint;
        internal Prepared(ContinuousMapSnapshot93 metadata,NativeRoamingCamera.Snapshot native,string mode)
        {
            _metadata=metadata with{Centre=(float[])metadata.Centre.Clone()};
            var detached=new NativeRoamingCamera();
            if(!detached.Restore(native,out string reason))throw new InvalidDataException(reason);
            _native=detached.Capture();_fingerprint=Fingerprint(metadata,native,mode);
        }
        internal ContinuousMapSnapshot93 Metadata()=>_metadata with{Centre=(float[])_metadata.Centre.Clone()};
        internal NativeRoamingCamera.Snapshot Native()
        {var copy=new NativeRoamingCamera();if(!copy.Restore(_native,out string reason))throw new InvalidOperationException(reason);return copy.Capture();}
        internal void RequireUnchanged(ContinuousMapSnapshot93? metadata,NativeRoamingCamera.Snapshot? native,string mode)
        {if(metadata is null||native is null||Fingerprint(metadata,native,mode)!=_fingerprint)throw new InvalidDataException("Prepared continuous camera metadata changed before publication.");}
    }
    internal static Prepared? Prepare(ContinuousMapSnapshot93? metadata,NativeRoamingCamera.Snapshot? native,string mode)
    {
        if(metadata is null)return null; // old-null semantics belong to existing camera admission
        ValidateMetadata(metadata);
        if(mode is not("Map view" or "Free roaming view"))throw new InvalidDataException("Continuous camera state requires its actual camera family.");
        if(native is not{IsAdopted:true}||!NativeRoamingCamera.Validate(native,out string reason))
            throw new InvalidDataException("Invalid continuous native camera continuation.");
        // The saved visual centre must represent the actual native orbit, not a
        // stale selected-train/previous-frame location. Preserve native desired
        // pivot separately (ordinary low-radius travel may have another target).
        float magnitude=Math.Max(1,Math.Max(Math.Abs(native.CurrentGroundPivot[0]),Math.Abs(native.CurrentGroundPivot[2])));
        float tolerance=.001f+magnitude*.000002f;
        if(Math.Abs(metadata.Centre[0]-native.CurrentGroundPivot[0])>tolerance||Math.Abs(metadata.Centre[1]-native.CurrentGroundPivot[2])>tolerance)
            throw new InvalidDataException("Continuous Map centre differs from its actual native orbit.");
        return new(metadata,native,mode);
    }
    internal static void ValidateMetadata(ContinuousMapSnapshot93 saved)
    {
        if(saved.Version!=1||saved.Centre is not{Length:2}||!float.IsFinite(saved.Centre[0])||!float.IsFinite(saved.Centre[1])||
            !float.IsFinite(saved.FlatPlane)||!float.IsFinite(saved.PreferredPitch)||saved.PreferredPitch< -MathF.PI*.5f||saved.PreferredPitch>0||
            !float.IsFinite(saved.Scale)||saved.Scale<=0||!float.IsFinite(saved.Heading)||
            saved.RequestedRadius is float requested&&(!float.IsFinite(requested)||requested<=0))
            throw new InvalidDataException("Invalid continuous Map camera metadata; preserve the save.");
    }
    private static string Fingerprint(ContinuousMapSnapshot93 metadata,NativeRoamingCamera.Snapshot native,string mode)
        =>JsonSerializer.Serialize(new{Metadata=metadata,Native=native,Mode=mode});
}
