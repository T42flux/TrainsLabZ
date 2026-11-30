#if TRAINZLAB_PLAYER
using System.Text.Json;
namespace TrainzLab.Engine;
internal sealed record GeneratedJunctionState83(string SourceSha256,int Pc,bool Done,bool Ready,bool CycleComplete,
    int Running,int ChildrenRunning,JsonElement[] Locals,JsonElement[] Stack);
internal sealed class GeneratedJunctionCondition83
{
    private readonly Runtime.Sessions.JunctionCondition _condition;
    public bool Ready=>_condition.Ready;
    public bool CycleComplete=>_condition.CycleComplete;
    public bool Paused{get=>_condition.Paused;set=>_condition.Paused=value;}
    public bool RunOnce=>_condition.RunOnce;
    public long ExecutedInstructions=>0;
    public GeneratedJunctionCondition83(JsonElement properties,Func<string,int?> readDirection,
        Action<string,string,float> postMessage,Action retireChildren,Action<string> logger,bool start=true)
    {_condition=new(properties,readDirection,postMessage,retireChildren,logger,start);}
    public void Deliver(string major,string minor,string? sourceName)=>_condition.Deliver(major,minor,sourceName);
    public void EndCycle()=>_condition.EndCycle();
    public void Consume()=>_condition.Consume();
    public bool Predicate(string eventName)=>_condition.Predicate(eventName);
    public GeneratedJunctionState83 Capture()=>_condition.Capture();
    public void Restore(GeneratedJunctionState83 saved)=>_condition.Restore(saved);
}
#else
using System.Text.Json;
using TrainzLab.Engine.GeneratedScript83;

namespace TrainzLab.Engine;

internal sealed record GeneratedJunctionState83(string SourceSha256,int Pc,bool Done,bool Ready,bool CycleComplete,
    int Running,int ChildrenRunning,JsonElement[] Locals,JsonElement[] Stack);

/// <summary>Live engine binding for the five generated original junction methods.
/// Native direction, posted messages and child retirement are supplied by their
/// existing owners. No fixture state or Python execution is used here.</summary>
internal sealed class GeneratedJunctionCondition83:Host
{
    private const string Item="_GslScope83_a59366b8a940aac1_JunctionListItem",List="_GslScope83_a59366b8a940aac1_JunctionListHandler";
    private const string Poll="$void@MultiJunctionAlignCheck::ThreadPollCondition()";
    private readonly Dictionary<string,Obj> objects=new(StringComparer.Ordinal);
    private readonly Func<string,int?> direction;
    private readonly Action<string,string,float> post;
    private readonly Action resetChildren;
    private readonly Action<string> log;
    private readonly Obj rule,list,mode;
    private Frame frame;
    private int budget;
    public bool Ready {get;private set;}
    public bool CycleComplete {get;private set;}
    public bool Paused {get;set;}
    public bool RunOnce {get;}
    public long ExecutedInstructions {get;private set;}

    public GeneratedJunctionCondition83(JsonElement properties,Func<string,int?> readDirection,
        Action<string,string,float> postMessage,Action retireChildren,Action<string> logger,bool start=true)
    {
        direction=readDirection;post=postMessage;resetChildren=retireChildren;log=logger;
        Obj Add(string id,string cls){var o=new Obj(id,cls);objects.Add(id,o);return o;}
        rule=Add("rule","MultiJunctionAlignCheck");list=Add("list",List);mode=Add("mode","GenericBoolHandler");
        mode.Data["value"]=SourceAuthoredNativePredicates83.JunctionAllMode(properties);
        RunOnce=CompiledSessionProperties83.Find(properties,"runonce/")is not{}once||CompiledSessionProperties83.Flag(once,"genericboolhandler.boolvalue",true);
        var owner=CompiledSessionProperties83.Find(properties,"junclist/")??properties;
        var rows=CompiledSessionProperties83.Find(owner,"genericlisthandler.listitems");
        if(rows is{}invalid&&invalid.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Original junction handler list is malformed.");
        var items=new List<object?>();
        if(rows is{}values)
        foreach(var row in values.EnumerateObject())
        {
            if(items.Count>=4096)throw new InvalidDataException("Too many original junction handlers.");
            if(row.Value.ValueKind!=JsonValueKind.Object){items.Add(null);continue;}
            string id="item:"+items.Count;
            var item=Add(id,Item);var choice=Add("choice:"+items.Count,"EnumeratedPropertyHandler");
            item.Fields[21]=CompiledSessionProperties83.Text(row.Value,"junctionlistitem.junctionname");item.Fields[22]=choice;
            item.Data["prefix"]=row.Name.TrimEnd('/');
            var setting=CompiledSessionProperties83.Find(row.Value,"junctionlistitem.junctionsetting");
            double number=setting is{}s?CompiledSessionProperties83.Number(s,"enumeratedpropertyhandler.itemindex",-1):-1;
            if(!double.IsFinite(number)||number<int.MinValue||number>int.MaxValue||Math.Truncate(number)!=number)
                throw new InvalidDataException("Original junction enum is not int32.");
            choice.Data["value"]=(int)number;choice.Data["set"]=setting is{}set&&set.ValueKind==JsonValueKind.Object&&number is>=0 and<=3;
            items.Add(item);
        }
        list.Fields[11]=items;rule.Fields[22]=mode;rule.Fields[23]=list;rule.Fields[25]=0;
        frame=Lifted.Create(Poll,rule);
        if(start)Run();
    }
    public override void Hit(int method,int offset)
    {ExecutedInstructions++;if(++budget>100000)throw new InvalidDataException("Generated junction execution budget exceeded.");}
    private void Run(){budget=0;Lifted.Run(frame,this);}
    private Obj? Junction(string name)
    {
        if(direction(name)is null)return null;
        string id="junction:"+name;
        if(!objects.TryGetValue(id,out var o)){o=new(id,"Junction");o.Data["name"]=name;objects.Add(id,o);}return o;
    }
    public void Deliver(string major,string minor,string? sourceName)
    {
        if(frame.Done)return;
        var wait=frame.Waiting.SingleOrDefault(w=>w.Major==major&&w.Minor==minor);
        if(wait is null)return;
        frame.Waiting.Clear();frame.Pc=wait.Target;
        frame.Push(new Message(major,minor,sourceName is null?null:Junction(sourceName)));Run();
    }
    public void EndCycle()=>CycleComplete=true;
    public void Consume()=>Ready=false;
    public override object? Invoke(object? receiver,int slot,object?[] arguments)
    {
        string cls=receiver switch{Obj o=>o.Class,ClassValue c=>c.Name,_=>throw new InvalidDataException("Generated junction receiver is null.")};
        if(!Lifted.Tables.TryGetValue(cls,out var table)||!table.TryGetValue(slot,out string? signature))throw new InvalidDataException("Unbound original junction slot.");
        if(Lifted.Signatures.Contains(signature))
        {
            var child=Lifted.Create(signature,(Obj)receiver!,arguments);Lifted.Run(child,this);
            if(!child.Done)throw new InvalidDataException("Unexpected nested junction suspension.");return child.Result;
        }
        var obj=receiver as Obj;
        switch(signature[(signature.IndexOf('@')+1)..])
        {
            case "EnumeratedPropertyHandler::IsEnumSet()":return Values.Truth(obj!.Data["set"])?1:0;
            case "EnumeratedPropertyHandler::GetItemIndex()":return obj!.Data["value"];
            case "Router::GetGameObject(string)":return Junction(Values.Text(arguments[0]));
            case "JunctionBase::GetDirection()":return direction(Values.Text(obj!.Data["name"]))??throw new InvalidDataException("Saved junction is no longer bound.");
            case "MapObject::GetLocalisedName()":return obj!.Data["name"];
            case "Interface::Log(string)":log(Values.Text(arguments[0]));return null;
            case "TrainUtil::StrSubst(string,string,string)":return Values.Text(arguments[0]).Replace(Values.Text(arguments[1]),Values.Text(arguments[2]),StringComparison.Ordinal);
            case "HTMLPropertyGroup::FindHandler(string)":return Values.Array(obj!.Field(11)).OfType<Obj>().FirstOrDefault(i=>Values.Text(i.Data["prefix"]).Equals(Values.Text(arguments[0]),StringComparison.OrdinalIgnoreCase));
            case "GenericBoolHandler::GetBoolValue()":return Values.Truth(obj!.Data["value"])?1:0;
            case "ScenarioBehavior::IsPaused()":return Paused?1:0;
            case "ScenarioBehavior::IsComplete()":return CycleComplete?1:0;
            case "ScenarioBehavior::WasComplete()":return CycleComplete&&RunOnce?1:0;
            case "ScenarioBehavior::Reset()":CycleComplete=false;return null;
            case "ConditionalScenarioBehavior::ResetChildren()":resetChildren();return null;
            case "ConditionalScenarioBehavior::UnpauseChildren()":Ready=true;return null;
            case "GameObject::PostMessage(GameObject,string,string,float)":
                if(!ReferenceEquals(arguments[0],rule))throw new InvalidDataException("Junction Timer changed receiver.");
                float delay=BitConverter.Int32BitsToSingle(Values.Int(arguments[3]));
                if(!float.IsFinite(delay)||delay<0)throw new InvalidDataException("Invalid generated junction Timer.");
                post(Values.Text(arguments[1]),Values.Text(arguments[2]),delay);return null;
            default:throw new InvalidDataException("No live generated junction binding: "+signature);
        }
    }
    public bool Predicate(string eventName)
    {
        string method=Values.Truth(mode.Data["value"])?"VerifyAll":"VerifyOne";
        var f=Lifted.Create("$bool@"+List+"::"+method+"(string)",list,eventName);
        budget=0;Lifted.Run(f,this);return Values.Truth(f.Result);
    }
    public GeneratedJunctionState83 Capture()=>new(Lifted.SourceSha256,frame.Pc,frame.Done,Ready,CycleComplete,
        Values.Int(rule.Field(17)),Values.Int(rule.Field(25)),
        frame.Locals.Select(v=>JsonSerializer.SerializeToElement(Values.Pack(v))).ToArray(),
        frame.Stack.Select(v=>JsonSerializer.SerializeToElement(Values.Pack(v))).ToArray());
    public void Restore(GeneratedJunctionState83 saved)
    {
        if(saved.SourceSha256!=Lifted.SourceSha256||saved.Locals.Length is<1 or>4||saved.Stack.Length>262144||
            saved.Running is<0 or>1||saved.ChildrenRunning is<0 or>1||!saved.Done&&saved.Pc!=52)
            throw new InvalidDataException("Generated junction checkpoint has a foreign source/continuation.");
        object? Decode(JsonElement v)
        {
            if(v.ValueKind==JsonValueKind.Null)return null;
            if(v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out int n))return n;
            if(v.ValueKind==JsonValueKind.String)return v.GetString();
            if(v.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Invalid generated junction value.");
            if(v.TryGetProperty("ref",out var reference))
            {
                string key=reference.GetString()??throw new InvalidDataException("Null generated reference.");
                if(objects.TryGetValue(key,out var o))return o;
                if(key.StartsWith("junction:",StringComparison.Ordinal))return Junction(key[9..])??throw new InvalidDataException("Foreign checkpoint junction.");
            }
            if(v.TryGetProperty("message",out var message)&&message.ValueKind==JsonValueKind.Array&&message.GetArrayLength()==3)
            {
                Obj? source=message[2].ValueKind==JsonValueKind.Null?null:Decode(JsonSerializer.SerializeToElement(new{ @ref=message[2].GetString()}))as Obj;
                return new Message(message[0].GetString()!,message[1].GetString()!,source);
            }
            throw new InvalidDataException("Unknown generated junction reference kind.");
        }
        var locals=saved.Locals.Select(Decode).ToList();var stack=saved.Stack.Select(Decode).ToList();
        if(!ReferenceEquals(locals[0],rule)||locals.Count>1&&locals[1]is not(0 or 1)||stack.Any(v=>v is not null))
            throw new InvalidDataException("Generated junction checkpoint local/stack ABI differs.");
        frame=Lifted.Create(Poll,rule);frame.Pc=saved.Pc;frame.Done=saved.Done;frame.Locals=locals;frame.Stack=stack;
        frame.Waiting=saved.Done?[]:[new("Junction","Toggled",52),new("Timer","Tick",268)];
        rule.Fields[17]=saved.Running;rule.Fields[25]=saved.ChildrenRunning;Ready=saved.Ready;CycleComplete=saved.CycleComplete;
    }
}

#endif
