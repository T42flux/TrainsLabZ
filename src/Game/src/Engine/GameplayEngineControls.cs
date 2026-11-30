namespace TrainzLab.Engine;

/// <summary>Normal train's shared control stores and simulation clock.
/// Admission here is application policy; full original manager scheduling and
/// independent movement are separate owners still awaiting integration.</summary>
public sealed class GameplayEngineControls
{
    public NativeManagerControlGraph Graph {get;}=new();
    public NativeEngineControlTick.Controls Controls=>Graph.EngineControls;
    public float Clock {get;set;}
    public GameplayEngineControls()
    {
        Controls.TrainHandle=0;Controls.Brake.TrainMode=0;Controls.Brake.Reverser=2;
        Controls.EpPosition=1;Controls.AuxiliaryTimestamp=-1;Controls.Mode=1;
    }
    public void Prepare(TrainPhysicsState state,float input)
    {
        Controls.Brake.RequestTrainHandle(state.TrainBrake switch {
            TrainBrakeLevel.Release=>0,TrainBrakeLevel.Initial=>1,TrainBrakeLevel.Partial=>1.5f,
            TrainBrakeLevel.Full=>2,_=>4});
        Controls.Independent=Math.Clamp(state.IndependentBrake,0,1)*32;
        Controls.Input=input;
        // The current application mover uses positive travel-relative momentum.
        // Physical direction/orientation belongs to the forthcoming native mover.
        Controls.Brake.Reverser=state.Reverser==0?1:2;
    }
    public Snapshot Capture()=>new(){Clock=Clock,TrainHandle=Controls.TrainHandle,TrainMode=Controls.Brake.TrainMode,
        Reverser=Controls.Brake.Reverser,DynamicMode=Controls.Brake.DynamicMode,Independent=Controls.Independent,
        EpSelector=Controls.EpSelector,EpPosition=Controls.EpPosition,Input=Controls.Input,
        AuxiliaryTimestamp=Controls.AuxiliaryTimestamp,Mode=Controls.Mode};
    public void Restore(Snapshot? s)
    {
        if(s is null)return;
        if(!s.Valid())throw new InvalidDataException("Invalid saved shared engine controls.");
        Clock=s.Clock;Controls.TrainHandle=s.TrainHandle;Controls.Brake.TrainMode=s.TrainMode;
        Controls.Brake.Reverser=s.Reverser;Controls.Brake.DynamicMode=s.DynamicMode;Controls.Independent=s.Independent;
        Controls.EpSelector=s.EpSelector;Controls.EpPosition=s.EpPosition;Controls.Input=s.Input;
        Controls.AuxiliaryTimestamp=s.AuxiliaryTimestamp;Controls.Mode=s.Mode;
    }
    public sealed class Snapshot
    {
        public int Version {get;set;}=1;
        public float Clock {get;set;}
        public float TrainHandle {get;set;}
        public int TrainMode {get;set;}
        public int Reverser {get;set;}
        public int DynamicMode {get;set;}
        public float Independent {get;set;}
        public uint EpSelector {get;set;}
        public uint EpPosition {get;set;}
        public float Input {get;set;}
        public float AuxiliaryTimestamp {get;set;}
        public uint Mode {get;set;}
        public bool Valid()=>Version==1&&float.IsFinite(Clock)&&Clock>=0&&float.IsFinite(TrainHandle)&&
            float.IsFinite(Independent)&&float.IsFinite(Input)&&float.IsFinite(AuxiliaryTimestamp)&&
            TrainMode is >=0 and <=4&&Reverser is >=0 and <=2&&DynamicMode is >=0 and <=2;
    }
}
