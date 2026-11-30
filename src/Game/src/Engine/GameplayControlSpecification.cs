namespace TrainzLab.Engine;

/// <summary>EngineData to recovered EngineSpecification motor fields. Flows
/// and pressures remain binary32. Source mapping: record80/spec-fields.json;
/// force fields from complete 8970f0/89b9c0 captures. No lbf/N round trip.</summary>
public static class GameplayControlSpecification
{
    private static readonly IReadOnlyDictionary<int,string> Flows=new Dictionary<int,string>{
        [0x80]="trainbrakepipe",[0x84]="epreservoir",[0x88]="no3pipe",[0x8c]="no4pipe",
        [0x90]="auxreservoirvent",[0x94]="auxreservoir_no3",[0x98]="auxreservoir_trainbrakepipe",
        [0x9c]="autobrakecylindervent",[0xa0]="auxreservoir_autobrakecylinder",
        [0xa4]="equaliser_mainreservoir",[0xa8]="equaliservent",[0xac]="equaliserventhandleoff",
        [0xb0]="equaliserventemergency",[0xb4]="no3pipevent",[0xb8]="no3pipe_mainreservoir",
        [0xbc]="compressor",[0xc0]="trainbrakepipe_reservoir",[0xc4]="trainbrakepipevent",
        [0xc8]="no3pipe_autobrakecylinder",[0xcc]="epreservoirpipe_autobrakecylinder",[0xd0]="mainreservoir_ep"};
    public static float Read(EngineData engine,int offset)
    {
        if(Flows.TryGetValue(offset,out var key))return engine.Flowsizes.GetValueOrDefault(key);
        return offset switch {
            0x128=>engine.Pressures.GetValueOrDefault("brakepipe"),
            0x12c=>engine.Pressures.GetValueOrDefault("brakeinitial"),
            0x130=>engine.Pressures.GetValueOrDefault("brakefull"),
            0x134=>engine.Pressures.GetValueOrDefault("indbrakefull"),
            0x168=>engine.FuelMassKg,
            // EngineSpec constructor (native 0x5dab64) stores the literal pool word
            // 0x47EA6000 = 120000.0f unconditionally at +0x178 (vstr after vldr at
            // native 0x5db80c/0x5db814), unlike its token-driven neighbours. This is the
            // channel publisher's specification scale; it is a specification constant,
            // not catalog or route data.
            0x178=>120000f,
            0x174=>engine.MaxSpeedMps,0x180=>engine.MaxAccelLbf,0x184=>engine.MaxDecelLbf,
            0x188=>engine.ThrottleNotches,
            0x1f4=>engine.ThrottleAdjustmentRate,
            _=>throw new ArgumentOutOfRangeException(nameof(offset),$"Unbound motor field {offset:x}")};
    }
    public static NativeDccForceSpec Force(VehiclePhysicsSpec vehicle,EngineData engine)=>new(){
        Mass=MathF.Max(vehicle.MassKg,1),MaximumSpeed=engine.MaxSpeedMps,
        Acceleration=engine.MaxAccelLbf,Deceleration=engine.MaxDecelLbf,
        Axles=engine.AxleCount,Surface=engine.SurfaceArea,
        MovingFriction=engine.MovingFrictionCoefficient,AirDrag=engine.AirDragCoefficient};
}
