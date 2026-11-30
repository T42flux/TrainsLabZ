using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Diagnostic checkpoint for the recovered longitudinal components.
/// Stores raw float bits and ordered stable model identities. This is not the
/// game save schema: source coordinates/cache generations, resources, native
/// manager lifecycle and external service continuation must be saved by their
/// owners before an authoritative gameplay save can use this state.</summary>
public sealed class NativeDccCoupledCheckpoint
{
    public int Version { get; set; } = 1;
    public int CompletedTicks { get; set; }
    public List<VehicleState> Vehicles { get; set; } = new();
    public Dictionary<string,ControlState> Controls { get; set; } = new();

    public sealed class VehicleState
    {
        public string Id { get; set; } = "";
        public string? Front { get; set; }
        public string? Rear { get; set; }
        public uint SlackBits { get; set; }
        public uint PreviousElapsedBits { get; set; }
        /// <summary>Native vehicle +0xb30 word. Flags[6] keeps the derived non-zero view for
        /// checkpoints written before the word was captured.</summary>
        public int MotionBlockerWord { get; set; }
        public bool[] Flags { get; set; } = Array.Empty<bool>();
        public ulong[] Fields { get; set; } = Array.Empty<ulong>();
    }

    public sealed class ControlState
    {
        public uint HandleBits { get; set; }
        public uint TransitionBits { get; set; }
        public int Mode { get; set; }
        public int Reverser { get; set; }
        public int DynamicMode { get; set; }
    }

    public static NativeDccCoupledCheckpoint Capture(
        IReadOnlyList<NativeDccCoupledVehicle> vehicles,
        IReadOnlyDictionary<string,NativeBrakeControls> controls,int completedTicks)
    {
        var result=new NativeDccCoupledCheckpoint{CompletedTicks=completedTicks};
        foreach(var vehicle in vehicles)
        {
            var v=vehicle.Coupler;var f=vehicle.Force;var m=f.Motion;var e=vehicle.Effort;
            result.Vehicles.Add(new(){Id=v.Id,Front=v.Front?.Id,Rear=v.Rear?.Id,SlackBits=BitConverter.SingleToUInt32Bits(v.SlackMeters),PreviousElapsedBits=BitConverter.SingleToUInt32Bits(e.PreviousElapsed),
                MotionBlockerWord=v.MotionBlockerWord,
                Flags=new[]{v.FrontConnected,v.RearConnected,v.HasControls,v.HasManager,v.HasPhysics,v.Frozen,v.MotionBlockerWord!=0,m.Inactive},
                Fields=new[]{v.MassKg,v.MomentumKgMps,v.FrontGapMeters,v.RearGapMeters,v.PredictionMeters,v.CorrectionMeters,v.RemainderMeters,v.FrontAccumulator,v.RearAccumulator,v.FrontReadback,v.RearReadback,
                    m.Momentum,m.PreviousMomentum,m.Load,m.ControlImpulse,f.ResistanceForce,e.SecondaryImpulse,e.SmoothedForce,e.SmoothedSecondary}.Select(BitConverter.DoubleToUInt64Bits).ToArray()});
        }
        foreach(var pair in controls)
        {
            var c=pair.Value;result.Controls.Add(pair.Key,new(){HandleBits=BitConverter.SingleToUInt32Bits(c.TrainHandle),TransitionBits=BitConverter.SingleToUInt32Bits(c.TransitionInput),Mode=c.TrainMode,Reverser=c.Reverser,DynamicMode=c.DynamicMode});
        }
        result.Validate();return result;
    }

    private void Validate()
    {
        if(Version!=1||CompletedTicks<0)throw new InvalidDataException("Unsupported component checkpoint.");
        var ids=new HashSet<string>(StringComparer.Ordinal);
        foreach(var v in Vehicles)
            if(string.IsNullOrWhiteSpace(v.Id)||!ids.Add(v.Id)||v.Flags.Length!=8||v.Fields.Length!=19)throw new InvalidDataException("Invalid component vehicle identity or field layout.");
        foreach(var v in Vehicles)
            if(v.Front is not null&&!ids.Contains(v.Front)||v.Rear is not null&&!ids.Contains(v.Rear))throw new InvalidDataException("Checkpoint peer identity is absent.");
        if(Controls.Keys.Any(string.IsNullOrWhiteSpace))throw new InvalidDataException("Checkpoint control identity is empty.");
    }

    public NativeDccCoupledVehicle[] Restore(out Dictionary<string,NativeBrakeControls> controls)
    {
        Validate();var vehicles=new NativeDccCoupledVehicle[Vehicles.Count];
        for(int i=0;i<Vehicles.Count;i++)
        {
            var row=Vehicles[i];var d=row.Fields.Select(BitConverter.UInt64BitsToDouble).ToArray();var b=row.Flags;
            var v=new NativeMotionVehicle{Id=row.Id,MassKg=d[0],MomentumKgMps=d[1],FrontGapMeters=d[2],RearGapMeters=d[3],PredictionMeters=d[4],CorrectionMeters=d[5],RemainderMeters=d[6],
                FrontAccumulator=d[7],RearAccumulator=d[8],FrontReadback=d[9],RearReadback=d[10],SlackMeters=BitConverter.UInt32BitsToSingle(row.SlackBits),
                FrontConnected=b[0],RearConnected=b[1],HasControls=b[2],HasManager=b[3],HasPhysics=b[4],Frozen=b[5],
                MotionBlockerWord=row.MotionBlockerWord!=0?row.MotionBlockerWord:(b[6]?1:0)};
            var vehicle=new NativeDccCoupledVehicle{Coupler=v};var m=vehicle.Force.Motion;var e=vehicle.Effort;
            m.Momentum=d[11];m.PreviousMomentum=d[12];m.Load=d[13];m.ControlImpulse=d[14];m.Inactive=b[7];vehicle.Force.ResistanceForce=d[15];
            e.SecondaryImpulse=d[16];e.SmoothedForce=d[17];e.SmoothedSecondary=d[18];e.PreviousElapsed=BitConverter.UInt32BitsToSingle(row.PreviousElapsedBits);vehicles[i]=vehicle;
        }
        var byId=vehicles.ToDictionary(v=>v.Coupler.Id,StringComparer.Ordinal);
        for(int i=0;i<Vehicles.Count;i++)
        {
            vehicles[i].Coupler.Front=Vehicles[i].Front is { } front?byId[front].Coupler:null;
            vehicles[i].Coupler.Rear=Vehicles[i].Rear is { } rear?byId[rear].Coupler:null;
        }
        controls=Controls.ToDictionary(p=>p.Key,p=>new NativeBrakeControls{TrainHandle=BitConverter.UInt32BitsToSingle(p.Value.HandleBits),TransitionInput=BitConverter.UInt32BitsToSingle(p.Value.TransitionBits),
            TrainMode=p.Value.Mode,Reverser=p.Value.Reverser,DynamicMode=p.Value.DynamicMode},StringComparer.Ordinal);
        return vehicles;
    }

    public string Serialize(){Validate();return JsonSerializer.Serialize(this,new JsonSerializerOptions{WriteIndented=true});}
    public static NativeDccCoupledCheckpoint Deserialize(string json)
    {
        var state=JsonSerializer.Deserialize<NativeDccCoupledCheckpoint>(json)??throw new InvalidDataException("Empty component checkpoint.");state.Validate();return state;
    }
}
