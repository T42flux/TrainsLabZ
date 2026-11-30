namespace TrainzLab.Engine;

public sealed partial class VehicleRailSupport
{
    private PreparedSupport31? workerSupport31;
    /// <summary>OWNER ONLY: materialize actual runtime88 _prepared136 before jobs.
    /// Reuse immutable result for this support/network lifetime, not per car.</summary>
    public PreparedSupport31? CapturePreparedSupport31()
    {
        if(_network.Turntables is not null&&_network.Turntables is not TurntableNetwork)return null;
        if(workerSupport31 is{}captured)return captured;
        var prepared=_prepared136 is{}lazy?lazy.Value:this;
        return workerSupport31=new(_network,prepared._heads,prepared._chunky,prepared._projection);
    }
}
