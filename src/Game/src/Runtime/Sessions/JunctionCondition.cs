using System.Text.Json;
using TrainzLab.Engine;

namespace TrainzLab.Runtime.Sessions;

/// <summary>Typed junction condition and event/timer lifecycle. Legacy checkpoint
/// fields are a compatibility codec only; no frame, stack or opcode is executed.</summary>
internal sealed class JunctionCondition
{
    internal const string LibrarySourceSha="0f5a304966b7a35fbef1de04cddc3b9ca8440f70bf69d1e5a485027e9fde8b41";
    private sealed record Requirement(string Name,int Setting,bool Valid);
    private readonly Requirement?[] _requirements;
    private readonly bool _all;
    private readonly Func<string,int?> _direction;
    private readonly Action<string,string,float> _post;
    private readonly Action _resetChildren;
    private readonly Action<string> _log;
    private bool _done,_pending,_childrenRunning,_running;
    private JsonElement[] _legacyLocals;
    private JsonElement[] _legacyStack=[];
    public bool Ready {get;private set;}
    public bool CycleComplete {get;private set;}
    public bool Paused {get;set;}
    public bool RunOnce {get;}

    public JunctionCondition(JsonElement properties,Func<string,int?> direction,Action<string,string,float> post,
        Action resetChildren,Action<string> log,bool start)
    {
        _direction=direction;_post=post;_resetChildren=resetChildren;_log=log;
        _all=SourceAuthoredNativePredicates83.JunctionAllMode(properties);
        var once=CompiledSessionProperties83.Find(properties,"runonce/");
        RunOnce=once is null||CompiledSessionProperties83.Flag(once.Value,"genericboolhandler.boolvalue",true);
        var owner=CompiledSessionProperties83.Find(properties,"junclist/")??properties;
        var rows=CompiledSessionProperties83.Find(owner,"genericlisthandler.listitems");var requirements=new List<Requirement?>();
        if(rows is{}values)
        {
            if(values.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Junction requirements must be an object list.");
            foreach(var row in values.EnumerateObject())
            {
                if(requirements.Count>=4096)throw new InvalidDataException("Too many junction requirements.");
                if(row.Value.ValueKind!=JsonValueKind.Object){requirements.Add(null);continue;}
                var setting=CompiledSessionProperties83.Find(row.Value,"junctionlistitem.junctionsetting");
                double value=setting is{}s?CompiledSessionProperties83.Number(s,"enumeratedpropertyhandler.itemindex",-1):-1;
                if(!double.IsFinite(value)||value<int.MinValue||value>int.MaxValue||Math.Truncate(value)!=value)
                    throw new InvalidDataException("Junction setting must be an integer.");
                requirements.Add(new(CompiledSessionProperties83.Text(row.Value,"junctionlistitem.junctionname"),(int)value,
                    setting is{ValueKind:JsonValueKind.Object}&&value is>=0 and<=3));
            }
        }
        _requirements=requirements.ToArray();_legacyLocals=[JsonSerializer.SerializeToElement(new{@ref="rule"}),JsonSerializer.SerializeToElement(0)];
        if(start){_running=true;_post("Timer","Tick",0);}
    }

    public bool Predicate(string eventName)
    {
        foreach(var requirement in _requirements)
        {
            if(requirement is null)return false;
            bool matches=Matches(requirement,eventName);
            if(_all&&!matches)return false;
            if(!_all&&matches)return true;
        }
        return _all;
    }

    private bool Matches(Requirement requirement,string eventName)
    {
        if(!requirement.Valid){_log("Junction condition has no desired state: "+requirement.Name);return false;}
        int? current=_direction(requirement.Name);
        if(current is null){_log("Junction condition has no current object: "+requirement.Name);return false;}
        return requirement.Setting==3&&eventName==requirement.Name||current.Value==requirement.Setting;
    }

    public void Deliver(string major,string minor,string? sourceName)
    {
        if(_done)return;
        if(major=="Junction"&&minor=="Toggled")
        {
            if(Paused){Stop();return;}
            bool known=sourceName is not null&&_direction(sourceName)is not null;
            _legacyLocals=[JsonSerializer.SerializeToElement(new{@ref="rule"}),JsonSerializer.SerializeToElement(_pending?1:0),
                JsonSerializer.SerializeToElement(new{message=new object?[]{major,minor,known?"junction:"+sourceName:null}}),
                known?JsonSerializer.SerializeToElement(new{@ref="junction:"+sourceName}):JsonSerializer.SerializeToElement<object?>(null)];
            if(known&&Predicate(sourceName!))_pending=true;
            SyncLegacyPending();_post("Timer","Tick",0);return;
        }
        if(major!="Timer"||minor!="Tick")return;
        if(Paused||CycleComplete&&RunOnce){Stop();return;}
        if(CycleComplete)
        {CycleComplete=false;_resetChildren();_childrenRunning=false;_post("Timer","Tick",1);return;}
        if(_pending)
        {
            if(!_childrenRunning){_childrenRunning=true;_resetChildren();Ready=true;}
            _pending=false;SyncLegacyPending();
        }
        _post("Timer","Tick",1);
    }

    public void EndCycle()=>CycleComplete=true;
    public void Consume()=>Ready=false;
    private void Stop(){_done=true;_running=false;}
    private void SyncLegacyPending(){if(_legacyLocals.Length>1)_legacyLocals[1]=JsonSerializer.SerializeToElement(_pending?1:0);}
    public GeneratedJunctionState83 Capture()=>new(LibrarySourceSha,_done?454:52,_done,Ready,CycleComplete,
        _running?1:0,_childrenRunning?1:0,_legacyLocals.Select(v=>v.Clone()).ToArray(),_legacyStack.Select(v=>v.Clone()).ToArray());

    public void Restore(GeneratedJunctionState83 saved)
    {
        if(saved.SourceSha256!=LibrarySourceSha||saved.Locals.Length is<1 or>4||saved.Stack.Length>262144||
            saved.Running is<0 or>1||saved.ChildrenRunning is<0 or>1||!saved.Done&&saved.Pc!=52)
            throw new InvalidDataException("Foreign junction checkpoint.");
        if(!IsReference(saved.Locals[0],"rule"))throw new InvalidDataException("Junction checkpoint owner differs.");
        if(saved.Locals.Length>1&&(!saved.Locals[1].TryGetInt32(out int pending)||pending is<0 or>1))
            throw new InvalidDataException("Junction checkpoint pending state is invalid.");
        foreach(var value in saved.Stack)if(value.ValueKind!=JsonValueKind.Null)throw new InvalidDataException("Unexpected pending junction operand.");
        for(int i=2;i<saved.Locals.Length;i++)ValidateLegacyReference(saved.Locals[i]);
        _legacyLocals=saved.Locals.Select(v=>v.Clone()).ToArray();_legacyStack=saved.Stack.Select(v=>v.Clone()).ToArray();
        _pending=saved.Locals.Length>1&&saved.Locals[1].GetInt32()!=0;_done=saved.Done;_running=saved.Running!=0;
        _childrenRunning=saved.ChildrenRunning!=0;Ready=saved.Ready;CycleComplete=saved.CycleComplete;
    }

    private static bool IsReference(JsonElement value,string id)=>value.ValueKind==JsonValueKind.Object&&
        value.TryGetProperty("ref",out var reference)&&reference.ValueKind==JsonValueKind.String&&reference.GetString()==id;
    private void ValidateLegacyReference(JsonElement value)
    {
        if(value.ValueKind==JsonValueKind.Null||value.ValueKind==JsonValueKind.String||
            value.ValueKind==JsonValueKind.Number&&value.TryGetInt32(out _))return;
        if(value.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Invalid junction compatibility value.");
        if(value.TryGetProperty("ref",out var reference)&&reference.ValueKind==JsonValueKind.String)
        {
            string id=reference.GetString()!;
            if(id is "rule" or "list" or "mode")return;
            if(id.StartsWith("junction:",StringComparison.Ordinal)&&_direction(id[9..])is not null)return;
            foreach(string prefix in new[]{"item:","choice:"})
                if(id.StartsWith(prefix,StringComparison.Ordinal)&&int.TryParse(id[prefix.Length..],out int index)&&index>=0&&index<_requirements.Length&&_requirements[index]is not null)return;
        }
        if(value.TryGetProperty("message",out var message)&&message.ValueKind==JsonValueKind.Array&&message.GetArrayLength()==3&&
            message[0].ValueKind==JsonValueKind.String&&message[1].ValueKind==JsonValueKind.String)
        {
            if(message[2].ValueKind==JsonValueKind.Null)return;
            if(message[2].ValueKind==JsonValueKind.String)
            {string id=message[2].GetString()!;if(id.StartsWith("junction:",StringComparison.Ordinal)&&_direction(id[9..])is not null)return;}
        }
        throw new InvalidDataException("Unknown junction compatibility reference.");
    }
}
