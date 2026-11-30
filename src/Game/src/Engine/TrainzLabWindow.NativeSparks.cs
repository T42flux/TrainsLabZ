namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void UpdateNativeSparks()
    {
        if(_renderer is null)return;
        var ground=_nativeSession?.BogieGround;
        _renderer.NativeSparkTexturePath=ground?.SparkTexturePath;
        var live=_sim?.NativeWorld?.Managers.SelectMany(m=>m.Members)
            .Where(car=>car.SourceGeometry?.Motion.MotionBlockerWord==0).Select(car=>car.SourceKey).ToHashSet(StringComparer.Ordinal);
        //5467f0 unregisters the actual vehicle's world/DriverView owner before
        //the deferred destructor. Its FX stops drawing, but retains lifetime
        //ownership until410bbc removes the native vehicle and its Bogeys.
        _renderer.NativeSparks=ground is null||live is null?Array.Empty<NativeSparkDraw>():
            ground.Sparks.DrawRows.Where(row=>live.Contains(row.Vehicle)).ToArray();
    }
}
