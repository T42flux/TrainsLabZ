#if TRAINZLAB_PLAYER
using System.Text.Json;
namespace TrainzLab.Engine;
internal sealed record GeneratedStopStartState89(string SourceSha256,int Version,int Pc,bool Done,int Running,int ChildrenRunning,
    uint[] SniffedManagers,uint[] TrainReferences,JsonElement[] Locals,JsonElement[] Stack,uint[]? OtherReferences=null);
internal sealed record StopStartServices89(Func<bool> Paused,Func<bool> Complete,Func<bool> WasComplete,Action<bool> SetComplete,
    Action ResetSelf,Action ResetChildren,Action UnpauseChildren,Action UpdateChildren,
    Func<uint[]> TrainList,Func<uint,bool> IsTrain,Func<uint,bool> MatchesTrain,
    Action<string,string,float> Post,Action<string,string> Clear,Action<string> Log);
internal sealed class GeneratedStopStartCycle89
{
    private readonly Runtime.Sessions.StopStartCycle _cycle;
    public bool Done=>_cycle.Done;
    public IReadOnlyCollection<uint> Sniffed=>_cycle.Sniffed;
    public GeneratedStopStartCycle89(JsonElement properties,StopStartServices89 services,bool start=true)
    {_cycle=new(properties,services,start);}
    public void ExecuteRule()=>_cycle.ExecuteRule();
    public bool Deliver(CompiledRuleEvent83 message,uint actor)=>_cycle.Deliver(message,actor);
    public GeneratedStopStartState89 Capture()=>_cycle.Capture();
    public void Restore(GeneratedStopStartState89 saved)=>_cycle.Restore(saved);
    public static void Validate(GeneratedStopStartState89 saved)=>Runtime.Sessions.StopStartCycle.Validate(saved);
    public static void ValidateDetached(JsonElement properties,GeneratedStopStartState89 saved)
    {
        if(properties.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Stop/start rule properties must be an object.");
        Runtime.Sessions.StopStartCycle.Validate(saved);
    }
}
#else
using System.Text.Json;
using TrainzLab.Engine.GeneratedStopStart89;

namespace TrainzLab.Engine;

internal sealed record GeneratedStopStartState89(string SourceSha256,int Version,int Pc,bool Done,int Running,int ChildrenRunning,
    uint[] SniffedManagers,uint[] TrainReferences,JsonElement[] Locals,JsonElement[] Stack,uint[]? OtherReferences=null);

internal sealed record StopStartServices89(Func<bool> Paused,Func<bool> Complete,Func<bool> WasComplete,Action<bool> SetComplete,
    Action ResetSelf,Action ResetChildren,Action UnpauseChildren,Action UpdateChildren,
    Func<uint[]> TrainList,Func<uint,bool> IsTrain,Func<uint,bool> MatchesTrain,
    Action<string,string,float> Post,Action<string,string> Clear,Action<string> Log);

// Exact original lowered StopStart bodies; all queue/world/rule services are
// supplied by their real owners. No polled ReadyAfter replacement for delivery.
internal sealed class GeneratedStopStartCycle89 : Host
{
    const string Poll="$void@WaitTrainStopStart::ThreadPollCondition()";
    readonly StopStartServices89 services;
    readonly Dictionary<string,Obj> objects=new(StringComparer.Ordinal);
    readonly HashSet<uint> sniffed=[];
    readonly Obj rule,once,stop,filter;
    Frame frame;
    int budget;
    public bool Done=>frame.Done;
    public IReadOnlyCollection<uint> Sniffed=>sniffed;
    public GeneratedStopStartCycle89(JsonElement properties,StopStartServices89 services,bool start=true)
    {
        this.services=services;
        Obj Add(string id,string cls){var o=new Obj(id,cls);objects.Add(id,o);return o;}
        rule=Add("rule","WaitTrainStopStart");once=Add("once","GenericBoolHandler");stop=Add("stop","GenericBoolHandler");filter=Add("filter","TrainHelperInfo");
        once.Data["value"]=CompiledSessionProperties83.Find(properties,"runonce/")is not{}o||CompiledSessionProperties83.Flag(o,"genericboolhandler.boolvalue",true);
        stop.Data["value"]=CompiledSessionProperties83.Find(properties,"startstop/")is{}s&&CompiledSessionProperties83.Flag(s,"genericboolhandler.boolvalue");
        rule.Fields[16]=1;rule.Fields[17]=0;rule.Fields[21]=once;rule.Fields[22]=stop;rule.Fields[23]=filter;rule.Fields[25]=0;
        frame=Lifted.Create(Poll,rule);if(start)ExecuteRule();
    }
    public override void Hit(int method,int offset)
    {if(++budget>100000)throw new InvalidDataException("Original StopStart execution budget exceeded.");}
    void Run(){budget=0;Lifted.Run(frame,this);}
    Obj Train(uint id)
    {
        string key="train:"+id.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if(!objects.TryGetValue(key,out var obj)){obj=new(key,"Train");obj.Data["native"]=id;objects.Add(key,obj);}return obj;
    }
    // Conditional.ExecuteRule offsets0-65: start only when polling&&!running;
    // otherwise its original default GetConditionResult()==true resets/updates.
    public void ExecuteRule()
    {
        if(Values.Int(rule.Field(17))==0)
        {rule.Fields[17]=1;frame=Lifted.Create(Poll,rule);Run();}
        else{services.ResetChildren();services.UpdateChildren();}
    }
    public bool Deliver(CompiledRuleEvent83 message,uint actor)
    {
        bool addressed=message.Destination==actor;
        // Original Conditional.Init registers this handler in addition to Touch.
        // OnDelayedRestart offsets0-17 checks SOURCE==self, then ExecuteRule.
        // It is a registered callback, not one of ThreadPollCondition's waits,
        // so it also applies after that source thread has already exited.
        if(addressed&&message.Major=="ConditionalScenarioBehavior"&&message.Minor=="DelayedRestart")
        {
            if(message.Source!=actor)return false;
            ExecuteRule();return true;
        }
        if(frame.Done)return false;
        bool sniffedTrain=message.Major=="Train"&&message.Minor is "StoppedMoving" or "StartedMoving"&&
            sniffed.Contains(message.Source)&&(message.Destination==0||message.Destination==message.Source);
        if(!addressed&&!sniffedTrain)return false;
        var wait=frame.Waiting.SingleOrDefault(w=>w.Major==message.Major&&(w.Minor.Length==0||w.Minor==message.Minor));
        if(wait is null)return false;
        Obj? source;
        if(message.Source==actor)source=rule;
        else if(message.Source==0)source=null;
        else if(objects.TryGetValue("train:"+message.Source,out var known))source=known;
        else if(services.IsTrain(message.Source))source=Train(message.Source);
        else
        {
            string id="object:"+message.Source;
            if(!objects.TryGetValue(id,out source)){source=new(id,"GameObject");source.Data["native"]=message.Source;objects.Add(id,source);}
        }
        frame.Waiting.Clear();frame.Pc=wait.Target;frame.Push(new Message(message.Major,message.Minor,source));Run();return true;
    }
    public override object? Invoke(object? receiver,int slot,object?[] arguments)
    {
        string cls=receiver switch{Obj o=>o.Class,ClassValue c=>c.Name,_=>throw new InvalidDataException("Original StopStart receiver is null.")};
        if(!Lifted.Tables.TryGetValue(cls,out var table)||!table.TryGetValue(slot,out string? signature))throw new InvalidDataException("Unbound original StopStart slot.");
        if(Lifted.Signatures.Contains(signature))
        {var child=Lifted.Create(signature,(Obj)receiver!,arguments);Lifted.Run(child,this);if(!child.Done)throw new InvalidDataException("Unexpected nested StopStart suspension.");return child.Result;}
        var obj=receiver as Obj;
        switch(signature[(signature.IndexOf('@')+1)..])
        {
            case "World::GetTrainList()":
                var ids=services.TrainList();if(ids.Length>65536||ids.Distinct().Count()!=ids.Length||ids.Any(i=>i is 0 or uint.MaxValue))throw new InvalidDataException("Invalid actual source train list.");
                return ids.Select(i=>(object?)Train(i)).ToList();
            case "GameObject::Sniff(GameObject,string,string,bool)":
                if(!ReferenceEquals(obj,rule)||arguments[0]is not Obj train||train.Class!="Train"||Values.Text(arguments[1])!="Train"||Values.Text(arguments[2])is not("StartedMoving"or"StoppedMoving"))throw new InvalidDataException("Original StopStart sniff endpoint differs.");
                uint id=(uint)train.Data["native"]!;if(Values.Truth(arguments[3]))sniffed.Add(id);else sniffed.Remove(id);return null;
            case "TrainHelperInfo::DoesMatch(Train)":return arguments[0]is Obj t&&t.Class=="Train"&&services.MatchesTrain((uint)t.Data["native"]!)?1:0;
            case "GenericBoolHandler::GetBoolValue()":return Values.Truth(obj!.Data["value"])?1:0;
            case "ScenarioBehavior::IsPaused()":return services.Paused()?1:0;
            case "ScenarioBehavior::IsComplete()":return services.Complete()?1:0;
            case "ScenarioBehavior::WasComplete()":return services.WasComplete()?1:0;
            case "ScenarioBehavior::SetComplete(bool)":services.SetComplete(Values.Truth(arguments[0]));return null;
            case "ScenarioBehavior::Reset()":services.ResetSelf();return null;
            case "ConditionalScenarioBehavior::ResetChildren()":services.ResetChildren();return null;
            case "ConditionalScenarioBehavior::UnpauseChildren()":services.UnpauseChildren();return null;
            case "GameObject::ClearMessages(string,string)":services.Clear(Values.Text(arguments[0]),Values.Text(arguments[1]));return null;
            case "GameObject::PostMessage(GameObject,string,string,float)":
                if(!ReferenceEquals(arguments[0],rule))throw new InvalidDataException("Original StopStart Timer changed target.");
                services.Post(Values.Text(arguments[1]),Values.Text(arguments[2]),BitConverter.Int32BitsToSingle(Values.Int(arguments[3])));return null;
            case "Interface::Log(string)":services.Log(Values.Text(arguments[0]));return null;
            default:throw new InvalidDataException("No actual StopStart source binding: "+signature);
        }
    }
    public GeneratedStopStartState89 Capture()=>new(Lifted.SourceSha256,1,frame.Pc,frame.Done,Values.Int(rule.Field(17)),Values.Int(rule.Field(25)),sniffed.Order().ToArray(),
        objects.Values.Where(o=>o.Class=="Train").Select(o=>(uint)o.Data["native"]!).Order().ToArray(),
        frame.Locals.Select(v=>JsonSerializer.SerializeToElement(Values.Pack(v))).ToArray(),frame.Stack.Select(v=>JsonSerializer.SerializeToElement(Values.Pack(v))).ToArray(),
        objects.Values.Where(o=>o.Id.StartsWith("object:",StringComparison.Ordinal)).Select(o=>(uint)o.Data["native"]!).Order().ToArray());
    public static void Validate(GeneratedStopStartState89 saved)
    {
        if(saved.Locals is null||saved.Stack is null||saved.SniffedManagers is null||saved.TrainReferences is null)
            throw new InvalidDataException("Saved original StopStart carrier is incomplete.");
        if(saved.SourceSha256!=Lifted.SourceSha256||saved.Version!=1||saved.Locals.Length is<2 or>3||saved.Stack.Length>262144||
            saved.Running is<0 or>1||saved.ChildrenRunning is<0 or>1||
            !saved.Done&&(saved.Pc!=66||saved.Running!=1)||saved.Done&&(saved.Running!=0||saved.Pc is not(66 or 168))||
            saved.SniffedManagers.Length>65536||saved.TrainReferences.Length>65536||
            saved.TrainReferences.Any(i=>i is 0 or uint.MaxValue)||saved.TrainReferences.Distinct().Count()!=saved.TrainReferences.Length||
            (saved.OtherReferences?.Length??0)>65536||(saved.OtherReferences??[]).Any(i=>i is 0 or uint.MaxValue||saved.TrainReferences.Contains(i))||
            (saved.OtherReferences??[]).Distinct().Count()!=(saved.OtherReferences?.Length??0)||
            saved.SniffedManagers.Distinct().Count()!=saved.SniffedManagers.Length||saved.SniffedManagers.Any(i=>!saved.TrainReferences.Contains(i)))
            throw new InvalidDataException("Saved original StopStart frame/source differs.");
        // At this exact lowered select/exit boundary, only void-call null results
        // remain on the operand stack. Keep ALL of them, including their count;
        // do not replace the source stack by an invented empty stack on restore.
        if(saved.Stack.Any(v=>v.ValueKind!=JsonValueKind.Null))
            throw new InvalidDataException("Saved StopStart operand stack has a foreign value at the source wait boundary.");
        if(saved.Locals[0].ValueKind!=JsonValueKind.Object||saved.Locals[0].EnumerateObject().Count()!=1||
            !saved.Locals[0].TryGetProperty("ref",out var self)||self.ValueKind!=JsonValueKind.String||self.GetString()!="rule"||
            saved.Locals[1].ValueKind!=JsonValueKind.Number||!saved.Locals[1].TryGetInt32(out int pending)||pending is not(0 or 1))
            throw new InvalidDataException("Saved StopStart source self/pending locals differ.");
        if(saved.Locals.Length==3)
        {
            var local=saved.Locals[2];
            if(local.ValueKind!=JsonValueKind.Object||local.EnumerateObject().Count()!=1||!local.TryGetProperty("message",out var message)||
                message.ValueKind!=JsonValueKind.Array||message.GetArrayLength()!=3||message[0].ValueKind!=JsonValueKind.String||message[0].GetString()!="Train"||
                message[1].ValueKind!=JsonValueKind.String||message[2].ValueKind is not(JsonValueKind.Null or JsonValueKind.String))
                throw new InvalidDataException("Saved StopStart retained Train message differs from its source local.");
        }
    }
    public static void ValidateDetached(JsonElement properties,GeneratedStopStartState89 saved)
    {
        StopStartServices89 noLive=new(()=>throw new InvalidOperationException("Detached StopStart called live pause."),()=>throw new InvalidOperationException("Detached StopStart called live completion."),()=>throw new InvalidOperationException("Detached StopStart called live history."),
            _=>throw new InvalidOperationException("Detached StopStart mutated completion."),()=>throw new InvalidOperationException("Detached StopStart reset live self."),()=>throw new InvalidOperationException("Detached StopStart reset live child."),()=>throw new InvalidOperationException("Detached StopStart activated live child."),()=>throw new InvalidOperationException("Detached StopStart dispatched live callback."),
            ()=>throw new InvalidOperationException("Detached StopStart queried live trains."),_=>throw new InvalidOperationException("Detached StopStart queried live identity."),_=>throw new InvalidOperationException("Detached StopStart queried live predicate."),
            (_,_,_)=>throw new InvalidOperationException("Detached StopStart posted."),(_,_)=>throw new InvalidOperationException("Detached StopStart cleared messages."),_=>throw new InvalidOperationException("Detached StopStart logged live work."));
        new GeneratedStopStartCycle89(properties,noLive,start:false).Restore(saved);
    }
    public void Restore(GeneratedStopStartState89 saved)
    {
        Validate(saved);foreach(uint id in saved.TrainReferences)_=Train(id);
        foreach(uint id in saved.OtherReferences??[]){var o=new Obj("object:"+id,"GameObject");o.Data["native"]=id;objects.Add(o.Id,o);}
        sniffed.Clear();sniffed.UnionWith(saved.SniffedManagers);
        object? Decode(JsonElement v)
        {
            if(v.ValueKind==JsonValueKind.Null)return null;
            if(v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out int n))return n;
            if(v.ValueKind==JsonValueKind.Object&&v.TryGetProperty("ref",out var rr)&&objects.TryGetValue(rr.GetString()!,out var o))return o;
            if(v.ValueKind==JsonValueKind.Object&&v.TryGetProperty("message",out var m))
            {
                string? id=m[2].ValueKind==JsonValueKind.Null?null:m[2].GetString();
                if(id is not null&&(!objects.ContainsKey(id)||id!="rule"&&!id.StartsWith("train:",StringComparison.Ordinal)&&!id.StartsWith("object:",StringComparison.Ordinal)))
                    throw new InvalidDataException("StopStart saved message has a foreign source.");
                return new Message(m[0].GetString()!,m[1].GetString()!,id is null?null:objects[id]);
            }
            throw new InvalidDataException("Unknown original StopStart saved value.");
        }
        frame=Lifted.Create(Poll,rule);frame.Pc=saved.Pc;frame.Done=saved.Done;
        frame.Locals=saved.Locals.Select(Decode).ToList();frame.Stack=saved.Stack.Select(Decode).ToList();
        if(!saved.Done){frame.Waiting.Add(new("Train","",66));frame.Waiting.Add(new("Timer","Tick",168));}
        rule.Fields[17]=saved.Running;rule.Fields[25]=saved.ChildrenRunning;
    }
}

#endif
