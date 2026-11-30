using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Scene-owned source recipes and explicit process continuations.
/// Quantities are read/written through the actual owner's queue ledger. Input
/// and output changes are validated as a whole before any queue is mutated.</summary>
internal sealed class IndustryProcesses922
{
    internal sealed record Amount(string Queue,uint Quantity);
    internal sealed record Definition(string Name,double Duration,bool InitiallyEnabled,Amount[] Inputs,Amount[] Outputs);
    internal sealed record ProcessState(string Name,bool Enabled,int Phase,double Due,int EarliestFrame,
        bool InputApplied,bool OutputApplied,bool Active);
    internal sealed record Saved(string RecipeSha256,ProcessState[] Processes);
    private sealed class Process
    {
        internal required Definition Definition;
        internal bool Enabled,InputApplied,OutputApplied,Active;
        internal int Phase,EarliestFrame;
        internal double Due;
    }
    private readonly Dictionary<string,Process> processes=new(StringComparer.Ordinal);
    private readonly Func<string,uint> quantity,capacity;
    private readonly Action<string,uint> write;
    private readonly Action<string> notifyStarted,notifyFinished;
    private readonly Action<string,string> message;
    private double clock;
    private int frame;
    internal string RecipeSha256 {get;}
    private readonly string? previousRecipeSha256;
    internal IndustryProcesses922(JsonElement configuration,Func<string,uint> quantity,Func<string,uint> capacity,
        Action<string,uint> write,Action<string> notifyStarted,Action<string> notifyFinished,Action<string,string> message,
        JsonElement? previousConfiguration=null)
    {
        this.quantity=quantity;this.capacity=capacity;this.write=write;this.notifyStarted=notifyStarted;
        this.notifyFinished=notifyFinished;this.message=message;
        static string Digest(JsonElement recipe)=>
            Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(recipe.GetRawText())));
        RecipeSha256=Digest(configuration);
        previousRecipeSha256=previousConfiguration.HasValue?Digest(previousConfiguration.Value):null;
        foreach(var entry in configuration.EnumerateObject())
        {
            var value=entry.Value;double duration=Scalar(value,"duration",0);
            if(!double.IsFinite(duration)||duration<0)throw new InvalidDataException("Invalid original industry process duration.");
            Amount[] Read(string key)=>value.TryGetProperty(key,out var rows)?rows.EnumerateObject().Select(row=>
            {
                string name=row.Value.GetProperty("queue").GetString()??throw new InvalidDataException("Process has no original queue.");
                double amount=Scalar(row.Value,"amount",0);if(amount<0||amount>uint.MaxValue||amount!=Math.Truncate(amount))throw new InvalidDataException("Invalid original process quantity.");
                _=capacity(name);return new Amount(name,(uint)amount);
            }).ToArray():[];
            var definition=new Definition(entry.Name,duration,Scalar(value,"start-enabled",1)!=0,Read("inputs"),Read("outputs"));
            processes.Add(entry.Name,new(){Definition=definition,Enabled=definition.InitiallyEnabled});
        }
    }
    private static double Scalar(JsonElement value,string key,double fallback)
    {if(!value.TryGetProperty(key,out var v))return fallback;return v.ValueKind==JsonValueKind.Array?v[0].GetDouble():v.GetDouble();}
    private Process Own(string name)=>processes.TryGetValue(name,out var process)?process:
        throw new InvalidDataException("Unknown original industry process: "+name);
    internal bool IsEnabledAndStarted98(string name) => processes.TryGetValue(name,out var process) && process.Enabled && process.Active;
    internal bool HasAmount(string queue,bool output)=>processes.Values.Any(p=>(output?p.Definition.Outputs:p.Definition.Inputs).Any(a=>a.Queue==queue&&a.Quantity>0));
    private static Dictionary<string,ulong> Sum(IEnumerable<Amount> amounts)
    {
        var result=new Dictionary<string,ulong>(StringComparer.Ordinal);
        foreach(var amount in amounts)result[amount.Queue]=checked(result.GetValueOrDefault(amount.Queue)+amount.Quantity);
        return result;
    }
    private bool CanStart(Process process)
    {
        var input=Sum(process.Definition.Inputs);var output=Sum(process.Definition.Outputs);
        foreach(string queue in input.Keys.Concat(output.Keys).Distinct(StringComparer.Ordinal))
        {
            ulong count=quantity(queue),take=input.GetValueOrDefault(queue),add=output.GetValueOrDefault(queue);
            if(count>capacity(queue)||take>count||count-take+add>capacity(queue))return false;
        }
        return true;
    }
    internal void Tick(double now,int actualFrame)
    {
        if(!double.IsFinite(now)||now<clock||actualFrame<frame)throw new InvalidDataException("Industry process clock moved backwards.");
        clock=now;frame=actualFrame;
        foreach(var p in processes.Values)
        {
            if(p.Phase==0)
            {
                if(!p.Enabled||frame<p.EarliestFrame||!CanStart(p))
                {if(p.Active){p.Active=false;message("Process-Stop",p.Definition.Name);}continue;}
                p.Phase=1;p.InputApplied=p.OutputApplied=false;notifyStarted(p.Definition.Name);
            }
            else if(p.Phase==2&&clock>=p.Due&&frame>=p.EarliestFrame)
            {
                p.Phase=3;notifyFinished(p.Definition.Name);
            }
        }
    }
    internal bool Input(string name)
    {
        var p=Own(name);if(p.Phase!=1||p.InputApplied)throw new InvalidOperationException("Process input is not owned by its start continuation.");
        if(!CanStart(p))return false;
        var changes=Sum(p.Definition.Inputs).Select(row=>(row.Key,Value:checked(quantity(row.Key)-(uint)row.Value))).ToArray();
        foreach(var row in changes)write(row.Key,row.Value);p.InputApplied=true;return true;
    }
    internal void Started(string name)
    {
        var p=Own(name);if(p.Phase!=1||!p.InputApplied)throw new InvalidOperationException("Original process started without committed inputs.");
        p.Phase=2;p.Due=clock+p.Definition.Duration;p.EarliestFrame=checked(frame+1);
        if(!p.Active){p.Active=true;message("Process-Start",name);}
    }
    internal void Output(string name)
    {
        var p=Own(name);if(p.Phase!=3)throw new InvalidOperationException("Process output is not owned by its finish/animation continuation.");
        if(p.OutputApplied)return; // repeated source animation notifications cannot duplicate a recipe
        var amounts=Sum(p.Definition.Outputs);var changes=new List<(string Queue,uint Value)>();
        foreach(var row in amounts)
        {
            ulong result=(ulong)quantity(row.Key)+row.Value;
            if(result>capacity(row.Key))throw new InvalidOperationException("Source recipe output space was consumed by another owner.");
            changes.Add((row.Key,(uint)result));
        }
        foreach(var row in changes)write(row.Queue,row.Value);p.OutputApplied=true;
    }
    internal uint ReservedOutput(string queue)
    {
        ulong sum=0;foreach(var p in processes.Values.Where(p=>p.InputApplied&&!p.OutputApplied))
            sum+=Sum(p.Definition.Outputs).GetValueOrDefault(queue);
        if(sum>uint.MaxValue)throw new InvalidDataException("Industrial output reservation overflow.");return(uint)sum;
    }
    internal void Finished(string name)
    {
        var p=Own(name);if(p.Phase!=3||!p.OutputApplied)throw new InvalidOperationException("Original process finished before its output owner committed.");
        p.Phase=0;p.InputApplied=p.OutputApplied=false;p.EarliestFrame=checked(frame+1);
    }
    internal void Cancelled(string name)
    {
        var p=Own(name);if(p.Phase!=1||p.InputApplied)throw new InvalidOperationException("Cannot cancel an already committed process input.");
        p.Phase=0;p.EarliestFrame=checked(frame+1);if(p.Active){p.Active=false;message("Process-Stop",name);}
    }
    internal void Enable(string name,bool enabled)=>Own(name).Enabled=enabled;
    internal Saved Capture()=>new(RecipeSha256,processes.Values.Select(p=>new ProcessState(p.Definition.Name,p.Enabled,p.Phase,p.Due,p.EarliestFrame,p.InputApplied,p.OutputApplied,p.Active)).ToArray());
    internal void Restore(Saved state)
    {
        if(state is null||state.RecipeSha256!=RecipeSha256&&
            (previousRecipeSha256 is null||state.RecipeSha256!=previousRecipeSha256)||
            state.Processes is null||state.Processes.Length!=processes.Count||
            state.Processes.Select(p=>p.Name).Distinct(StringComparer.Ordinal).Count()!=processes.Count)
            throw new InvalidDataException("Original industry recipe checkpoint differs.");
        foreach(var row in state.Processes)
        {
            _=Own(row.Name);
            if(row.Phase is <0 or >3||!double.IsFinite(row.Due)||row.Due<0||row.EarliestFrame<0||
                row.Phase==0&&(row.InputApplied||row.OutputApplied)||row.Phase==1&&(row.InputApplied||row.OutputApplied)||
                row.Phase>=2&&!row.InputApplied||row.OutputApplied&&row.Phase!=3)
                throw new InvalidDataException("Invalid source process continuation.");
        }
        foreach(var row in state.Processes){var p=Own(row.Name);p.Enabled=row.Enabled;p.Phase=row.Phase;p.Due=row.Due;p.EarliestFrame=row.EarliestFrame;p.InputApplied=row.InputApplied;p.OutputApplied=row.OutputApplied;p.Active=row.Active;}
    }
}
