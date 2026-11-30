namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    // Originalf14ca0+12c is a reentrant coordinate-restore depth, incremented
    // and decremented by546b18/546ecc/547200. It is not a realism preference.
    private uint _nativeSpanRestoreDepth;
    public uint NativeSpanRestoreDepth=>_nativeSpanRestoreDepth;
    internal IDisposable SuppressNativeSpanDerailment()
    {
        _nativeSpanRestoreDepth=checked(_nativeSpanRestoreDepth+1);
        return new NativeSpanRestoreLease(this);
    }
    private sealed class NativeSpanRestoreLease(TrainSim world):IDisposable
    {
        private TrainSim? world=world;
        public void Dispose()
        {
            if(world is not{}owner)return;world=null;
            if(owner._nativeSpanRestoreDepth==0)throw new InvalidOperationException("Native span restore depth underflow.");
            owner._nativeSpanRestoreDepth--;
        }
    }

    /// <summary>Original body-publication tail53d8bc. Keep the depth/manager
    /// admission and the actual source point-cache producers before force1.
    /// Successful admission reloads its current manager for original msg1.</summary>
    public bool TryNativeSpanDerailment(TrainVehicle car)
    {
        if(_nativeSpanRestoreDepth!=0||NativeManagerIdentityOf(car)==0||
            car.SourceGeometry is not{}source||source.Coordinate.Edge<0||DerailState(car).Read())return false;
        var geometry=AuthoredGeometry?.Geometry??throw new InvalidOperationException("Missing native span geometry.");
        var b0=geometry.Point(source,NativeVehiclePoint.Bogie0).Coordinates;
        var centre=geometry.Point(source,NativeVehiclePoint.Centre).Coordinates;
        var b1=geometry.Point(source,NativeVehiclePoint.Bogie1).Coordinates;
        if(!NativeBogieSpanFailure.Evaluate(centre,b0,b1,source.Offsets.Bogie0,source.Offsets.Bogie1,NativeCoordinateSector)||
            !TryNativeDerailAdmission(car,1))return false;
        DriverMessageEvents.Post("$train_fmt_msg_consist_derailed1",NativeManagerIdentityOf(car));
        return true;
    }

    /// <summary>Original540898 failed traversal: force1 and then msg3 only
    /// after an actual admitted53a714 transaction. World permission remains.</summary>
    public void ApplyNativeTraversalDerailment(TrainVehicle car)
    {
        if(TryNativeDerailAdmission(car,1))
            DriverMessageEvents.Post("$train_fmt_msg_consist_derailed3",NativeManagerIdentityOf(car));
    }
}
