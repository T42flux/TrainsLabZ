using System.Text.Json;
using TrainzLab.Engine;

namespace TrainzLab.Runtime.Sessions;

/// <summary>Typed train stop/start condition. Actual queue, world and child
/// operations remain explicit services; legacy locals are decoded as data only.</summary>
internal sealed class StopStartCycle
{
    internal const string LibrarySourceSha="0c2e0b54a03015f047786b2816a91a8f2e084052d18b86d333dfd8da0411c31c";
    private readonly StopStartServices89 _services;
    private readonly bool _runOnce,_stopped;
    private readonly HashSet<uint> _sniffed=[],_trains=[],_other=[];
    private bool _done,_running,_childrenRunning,_pending;
    private int _legacyExit=66;
    private JsonElement[] _legacyLocals=[JsonSerializer.SerializeToElement(new{@ref="rule"}),JsonSerializer.SerializeToElement(0)];
    private JsonElement[] _legacyStack=[];
    public bool Done=>_done;
    public IReadOnlyCollection<uint> Sniffed=>_sniffed;

    public StopStartCycle(JsonElement properties,StopStartServices89 services,bool start)
    {
        _services=services;
        var once=CompiledSessionProperties83.Find(properties,"runonce/");
        _runOnce=once is null||CompiledSessionProperties83.Flag(once.Value,"genericboolhandler.boolvalue",true);
        var stopped=CompiledSessionProperties83.Find(properties,"startstop/");
        _stopped=stopped is{}s&&CompiledSessionProperties83.Flag(s,"genericboolhandler.boolvalue");
        if(start)ExecuteRule();
    }

    public void ExecuteRule()
    {
        if(_running){_services.ResetChildren();_services.UpdateChildren();return;}
        _running=true;_done=false;_pending=false;_legacyLocals=[JsonSerializer.SerializeToElement(new{@ref="rule"}),JsonSerializer.SerializeToElement(0)];
        _services.SetComplete(false);SniffTrains(true);_services.Post("Timer","Tick",0);
    }

    private void SniffTrains(bool enabled)
    {
        uint[] trains=_services.TrainList();
        if(trains.Length>65536||trains.Distinct().Count()!=trains.Length||trains.Any(id=>id is 0 or uint.MaxValue))
            throw new InvalidDataException("Invalid current train list for stop/start condition.");
        foreach(uint id in trains)
        {_trains.Add(id);if(enabled)_sniffed.Add(id);else _sniffed.Remove(id);}
    }

    public bool Deliver(CompiledRuleEvent83 message,uint actor)
    {
        bool addressed=message.Destination==actor;
        if(addressed&&message.Major=="ConditionalScenarioBehavior"&&message.Minor=="DelayedRestart")
        {if(message.Source!=actor)return false;ExecuteRule();return true;}
        if(_done)return false;
        bool sniffed=message.Major=="Train"&&message.Minor is "StoppedMoving" or "StartedMoving"&&
            _sniffed.Contains(message.Source)&&(message.Destination==0||message.Destination==message.Source);
        if(!addressed&&!sniffed)return false;
        if(message.Major=="Train")
        {
            _legacyExit=66;
            bool train=message.Source!=actor&&message.Source!=0&&(_trains.Contains(message.Source)||_services.IsTrain(message.Source));
            string? source;
            if(message.Source==actor)source="rule";
            else if(message.Source==0)source=null;
            else if(train){_trains.Add(message.Source);source="train:"+message.Source;}
            else{_other.Add(message.Source);source="object:"+message.Source;}
            _legacyLocals=[JsonSerializer.SerializeToElement(new{@ref="rule"}),JsonSerializer.SerializeToElement(_pending?1:0),
                JsonSerializer.SerializeToElement(new{message=new object?[]{message.Major,message.Minor,source}})];
            if(_services.Paused()){Stop();return true;}
            _pending=train&&_services.MatchesTrain(message.Source)&&message.Minor==(_stopped?"StoppedMoving":"StartedMoving");
            SyncPending();_services.Clear("Timer","Tick");_services.Post("Timer","Tick",0);return true;
        }
        if(message.Major!="Timer"||message.Minor!="Tick")return false;
        _legacyExit=168;
        if(_services.Paused()||_services.WasComplete()&&_runOnce){Stop();return true;}
        if(_services.Complete())
        {
            _services.ResetSelf();_services.ResetChildren();_childrenRunning=false;
            _services.Clear("Timer","Tick");_services.Post("Timer","Tick",1);return true;
        }
        if(_pending)
        {
            if(!_childrenRunning){_childrenRunning=true;_services.ResetChildren();_services.UnpauseChildren();}
            _pending=false;SyncPending();
        }
        _services.Clear("Timer","Tick");_services.Post("Timer","Tick",1);return true;
    }

    private void SyncPending()=>_legacyLocals[1]=JsonSerializer.SerializeToElement(_pending?1:0);
    private void Stop(){_services.Clear("Timer","Tick");SniffTrains(false);_running=false;_done=true;}
    public GeneratedStopStartState89 Capture()=>new(LibrarySourceSha,1,_done?_legacyExit:66,_done,_running?1:0,_childrenRunning?1:0,
        _sniffed.Order().ToArray(),_trains.Order().ToArray(),_legacyLocals.Select(v=>v.Clone()).ToArray(),_legacyStack.Select(v=>v.Clone()).ToArray(),_other.Order().ToArray());

    public static void Validate(GeneratedStopStartState89 saved)
    {
        if(saved.Locals is null||saved.Stack is null||saved.SniffedManagers is null||saved.TrainReferences is null||
            saved.SourceSha256!=LibrarySourceSha||saved.Version!=1||saved.Locals.Length is<2 or>3||saved.Stack.Length>262144||
            saved.Running is<0 or>1||saved.ChildrenRunning is<0 or>1||
            !saved.Done&&(saved.Pc!=66||saved.Running!=1)||saved.Done&&(saved.Running!=0||saved.Pc is not(66 or 168))||
            saved.SniffedManagers.Length>65536||saved.TrainReferences.Length>65536||
            saved.TrainReferences.Any(id=>id is 0 or uint.MaxValue)||saved.TrainReferences.Distinct().Count()!=saved.TrainReferences.Length||
            (saved.OtherReferences?.Length??0)>65536||(saved.OtherReferences??[]).Any(id=>id is 0 or uint.MaxValue||saved.TrainReferences.Contains(id))||
            (saved.OtherReferences??[]).Distinct().Count()!=(saved.OtherReferences?.Length??0)||
            saved.SniffedManagers.Distinct().Count()!=saved.SniffedManagers.Length||saved.SniffedManagers.Any(id=>!saved.TrainReferences.Contains(id)))
            throw new InvalidDataException("Foreign or incomplete stop/start checkpoint.");
        if(saved.Stack.Any(v=>v.ValueKind!=JsonValueKind.Null)||saved.Locals[0].ValueKind!=JsonValueKind.Object||
            saved.Locals[0].EnumerateObject().Count()!=1||!saved.Locals[0].TryGetProperty("ref",out var self)||self.GetString()!="rule"||
            saved.Locals[1].ValueKind!=JsonValueKind.Number||!saved.Locals[1].TryGetInt32(out int pending)||pending is not(0 or 1))
            throw new InvalidDataException("Invalid stop/start compatibility state.");
        if(saved.Locals.Length==3)
        {
            var value=saved.Locals[2];
            if(value.ValueKind!=JsonValueKind.Object||value.EnumerateObject().Count()!=1||!value.TryGetProperty("message",out var message)||
                message.ValueKind!=JsonValueKind.Array||message.GetArrayLength()!=3||message[0].ValueKind!=JsonValueKind.String||message[0].GetString()!="Train"||
                message[1].ValueKind!=JsonValueKind.String||message[2].ValueKind is not(JsonValueKind.Null or JsonValueKind.String))
                throw new InvalidDataException("Invalid retained stop/start message.");
            if(message[2].ValueKind==JsonValueKind.String)
            {
                string id=message[2].GetString()!;bool known=id=="rule";
                if(id.StartsWith("train:",StringComparison.Ordinal)&&uint.TryParse(id[6..],out uint train))known=saved.TrainReferences.Contains(train);
                else if(id.StartsWith("object:",StringComparison.Ordinal)&&uint.TryParse(id[7..],out uint other))known=(saved.OtherReferences??[]).Contains(other);
                if(!known)throw new InvalidDataException("Unknown stop/start message source.");
            }
        }
    }

    public void Restore(GeneratedStopStartState89 saved)
    {
        Validate(saved);_sniffed.Clear();_sniffed.UnionWith(saved.SniffedManagers);_trains.Clear();_trains.UnionWith(saved.TrainReferences);
        _other.Clear();_other.UnionWith(saved.OtherReferences??[]);_pending=saved.Locals[1].GetInt32()!=0;
        _running=saved.Running!=0;_childrenRunning=saved.ChildrenRunning!=0;_done=saved.Done;_legacyExit=saved.Pc;
        _legacyLocals=saved.Locals.Select(v=>v.Clone()).ToArray();_legacyStack=saved.Stack.Select(v=>v.Clone()).ToArray();
    }
}
