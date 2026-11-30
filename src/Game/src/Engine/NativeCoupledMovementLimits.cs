using System.Text.Json;

namespace TrainzLab.Engine;

public readonly record struct NativeClassifiedLimitObservation(bool Tip,bool ControlDirection,
    float Distance,ulong ObjectFlags,float ObjectSpeed);

/// <summary>Persistent per-vehicle cached movement limits. Connects the
/// recovered reset, two scans and replacement/filter arithmetic. The admitted
/// manager's ordered members and classified query observations are incoming
/// owners; this component does not infer objects or manager admission.</summary>
public sealed class NativeCoupledMovementLimits
{
    private readonly Dictionary<string,NativeMovementLimits> _states;
    public IReadOnlyList<string> Ids { get; }
    public NativeCoupledMovementLimits(IEnumerable<KeyValuePair<string,NativeMovementLimits>> states)
    {
        var rows=states.ToArray();Ids=rows.Select(r=>r.Key).ToArray();
        if(Ids.Any(string.IsNullOrWhiteSpace)||Ids.Distinct(StringComparer.Ordinal).Count()!=Ids.Count)
            throw new ArgumentException("Movement-limit identities must be unique and nonempty.",nameof(states));
        _states=rows.ToDictionary(r=>r.Key,r=>r.Value,StringComparer.Ordinal);
    }
    public NativeMovementLimits this[string id]=>_states[id];
    public void RefreshQueries(IReadOnlyList<string> members,
        Func<bool,IEnumerable<NativeSourceLimitObservation>> scan)
    {
        if(members.Count==0||members.Distinct(StringComparer.Ordinal).Count()!=members.Count||members.Any(id=>!_states.ContainsKey(id)))
            throw new InvalidDataException("Movement-limit query membership is invalid.");
        NativeMovementLimitRefresh.Refresh(members.Select(id=>_states[id]),tip=>{
            var target=_states[members[tip?0:members.Count-1]];
            foreach(var result in scan(tip))
            {
                var observation=result.Limit;
                if(observation.Tip!=tip)throw new InvalidDataException("Computed query returned the wrong tip.");
                NativeMovementLimitProducer.Consider(target,observation.Distance,observation.ObjectFlags,
                    observation.ObjectSpeed,tip,observation.ControlDirection);
            }
        });
    }
    public void Refresh(IReadOnlyList<string> members,IReadOnlyList<NativeClassifiedLimitObservation> observations)
    {
        if(members.Distinct(StringComparer.Ordinal).Count()!=members.Count||members.Any(id=>!_states.ContainsKey(id))||members.Count==0&&observations.Count>0)
            throw new InvalidDataException("Movement-limit manager membership is invalid.");
        NativeMovementLimitRefresh.Refresh(members.Select(id=>_states[id]),tip=>{
            foreach(var observation in observations.Where(o=>o.Tip==tip))
            {
                var target=_states[members[tip?0:members.Count-1]];
                NativeMovementLimitProducer.Consider(target,observation.Distance,observation.ObjectFlags,observation.ObjectSpeed,observation.Tip,observation.ControlDirection);
            }
        });
    }

    /// <summary>Diagnostic cache checkpoint; normal game saves and external
    /// query/manager lifecycle are not changed.</summary>
    public sealed class Checkpoint
    {
        public int Version { get; set; } = 1;
        public List<State> Vehicles { get; set; } = new();
        public sealed class State
        {
            public string Id { get; set; } = "";
            public bool FrontEnabled { get; set; }
            public bool RearEnabled { get; set; }
            public ulong FrontRemainingBits { get; set; }
            public ulong RearRemainingBits { get; set; }
            public uint FrontSpeedBits { get; set; }
            public uint RearSpeedBits { get; set; }
            public uint CurrentSpeedBits { get; set; }
        }
        private void Validate()
        {
            if(Version!=1||Vehicles.Any(v=>string.IsNullOrWhiteSpace(v.Id))||Vehicles.Select(v=>v.Id).Distinct(StringComparer.Ordinal).Count()!=Vehicles.Count)
                throw new InvalidDataException("Invalid movement-limit checkpoint version or identities.");
        }
        public static Checkpoint Capture(NativeCoupledMovementLimits bank)
        {
            var result=new Checkpoint();
            foreach(var id in bank.Ids)
            {
                var v=bank[id];result.Vehicles.Add(new(){Id=id,FrontEnabled=v.FrontEnabled,RearEnabled=v.RearEnabled,FrontRemainingBits=BitConverter.DoubleToUInt64Bits(v.FrontRemaining),RearRemainingBits=BitConverter.DoubleToUInt64Bits(v.RearRemaining),FrontSpeedBits=BitConverter.SingleToUInt32Bits(v.FrontSpeed),RearSpeedBits=BitConverter.SingleToUInt32Bits(v.RearSpeed),CurrentSpeedBits=BitConverter.SingleToUInt32Bits(v.CurrentSpeed)});
            }
            result.Validate();return result;
        }
        public void Restore(NativeCoupledMovementLimits bank)
        {
            Validate();if(!Vehicles.Select(v=>v.Id).SequenceEqual(bank.Ids,StringComparer.Ordinal))throw new InvalidDataException("Movement-limit membership or order changed.");
            foreach(var row in Vehicles)
            {
                var v=bank[row.Id];v.FrontEnabled=row.FrontEnabled;v.RearEnabled=row.RearEnabled;v.FrontRemaining=BitConverter.UInt64BitsToDouble(row.FrontRemainingBits);v.RearRemaining=BitConverter.UInt64BitsToDouble(row.RearRemainingBits);v.FrontSpeed=BitConverter.UInt32BitsToSingle(row.FrontSpeedBits);v.RearSpeed=BitConverter.UInt32BitsToSingle(row.RearSpeedBits);v.CurrentSpeed=BitConverter.UInt32BitsToSingle(row.CurrentSpeedBits);
            }
        }
        public string Serialize(){Validate();return JsonSerializer.Serialize(this,new JsonSerializerOptions{WriteIndented=true});}
        public static Checkpoint Deserialize(string json){var result=JsonSerializer.Deserialize<Checkpoint>(json)??throw new InvalidDataException("Empty movement-limit checkpoint.");result.Validate();return result;}
    }
}
