namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    private readonly NativeWorldCoordinateFrame _worldCoordinates=new();
    private readonly Dictionary<TrainVehicle,Func<double>?> _legacyCurveQueries=[];
    public uint NativeCoordinateSector {get=>_worldCoordinates.Sector;set=>_worldCoordinates.Receiver(value);}
    private void BindNativeSourceCurve(TrainVehicle car)
    {
        var state=car.Dynamics??throw new InvalidDataException("Missing native source curve physical owner.");
        if(_legacyCurveQueries.ContainsKey(car))return;
        _legacyCurveQueries.Add(car,state.CurveQuery);
        var authored=AuthoredGeometry??throw new InvalidDataException("Missing authored source curve route.");
        var source=car.SourceGeometry??throw new InvalidDataException("Missing admitted source curve car.");
        Func<uint> sector=()=>_worldCoordinates.Sector;
        state.CurveQuery=()=>NativeWorld is not null
            ?authored.Geometry.SourceCurveDegrees(source.Motion,sector)
            :_legacyCurveQueries[car]?.Invoke()??throw new InvalidDataException("No legacy curve query for "+car.SourceKey);
    }
}
