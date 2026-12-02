using System.Collections;
using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine;

const BindingFlags Members = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
string stage = Environment.GetEnvironmentVariable("BUILD93_PAYLOAD") ?? args[0];
string assetsRoot = Path.Combine(stage, "TrainzResources");
string map = Path.Combine(assetsRoot, "maps", "northbay-county-ts10");
string sourceInputs = Path.Combine(Path.GetDirectoryName(args[1])!, "trainz22-route-dependencies-live98", "northbay-garratt-steam-inputs");
var asm = typeof(TrainVehicle).Assembly;
Type TypeFor(string name) => asm.GetType("TrainzLab.Engine." + name, true)!;
object? Get(object owner, string field) => owner.GetType().GetProperty(field, Members)!.GetValue(owner);
object? Call(object owner, string method, params object?[] inputs) =>
    owner.GetType().GetMethod(method, Members)!.Invoke(owner, inputs);
object[] Rows(object? source) => ((IEnumerable)source!).Cast<object>().ToArray();

var scene = AssetLoader.Load(assetsRoot, "northbay-county-ts10");
var parts = scene.Placements.Where(row => Get(row, "IndustryRecordOffset98") is int).ToArray();
var groups = parts.GroupBy(row => (int)Get(row, "IndustryRecordOffset98")!).ToArray();
Require(parts.Length == 60 && groups.Length == 10 && groups.All(group =>
    group.Count() == 6 && group.Count(row => (string)Get(row,"IndustryBone98")! == "b.r.pipe") == 1 &&
    group.All(row => Get(row,"IndustryIdlePose98") is not null)), "The actual Northbay scene inputs lost a tank or spigot part.");

var sourceType = TypeFor("NativeIndustrySource83");
var source = sourceType.GetMethod("Load", Members, null, [typeof(string)], null)!.Invoke(null,[map])!;
var industries = Rows(Get(source,"Industries"));
var water = industries.Where(row => (bool)Get(row,"NorthbayWaterFilling98")!).ToArray();
Require(water.Length == 10 && industries.Count(row => Get(row,"RuntimeUnavailable98") is not null) == 27,
    "The tank gate changed a different Northbay industry.");
int offset = groups[0].Key;
Require(water.Any(row => (int)Get(row,"RecordOffset")! == offset), "The scene spigot does not join its report actor.");

var steamType = TypeFor("PreparedGarrattSteam98");
var steam = steamType.GetMethod("Load", Members)!.Invoke(null, new[]{"body","engine","coal","water"}
    .Select(name => (object)File.ReadAllBytes(Path.Combine(sourceInputs,name + ".chump"))).ToArray())!;
var spec = new VehiclePhysicsSpec
{
    Name = "Northbay Garratt", Traincar = "44700:8442", Source = "exact local asset",
    Engine = (EngineData)Get(steam,"Engine")!
};
typeof(VehiclePhysicsSpec).GetProperty("PreparedSteam98", Members)!.SetValue(spec,steam);
var template = (NativeProductInventory.Snapshot)Call(steam,"ProductTemplate",spec)!;
TrainVehicle MakeVehicle(NativeProductInventory.Snapshot stock)
{
    var v = new TrainVehicle
    {
        Name = "Northbay Garratt", Length = 15, Reversed = false, Spec = spec,
        Dynamics = new VehiclePhysicsState { Spec = spec, Products = NativeProductInventory.Restore(stock) }
    };
    typeof(TrainVehicle).GetProperty("NativeIdentity",Members)!.SetValue(v, (uint)1);
    return v;
}
TrainVehicle car = MakeVehicle(template);
uint Quantity() => car.Dynamics!.Products!.Queues.Single(queue => queue.Name == "load-water").Quantity;
var loadingType = TypeFor("NativeIndustryLoading83");
var effects = new List<object>();
var messages = new List<(string Major,string Minor)>();
Delegate EffectSink(Type argumentType)
{
    var value = Expression.Parameter(argumentType);
    return Expression.Lambda(typeof(Action<>).MakeGenericType(argumentType),
        Expression.Call(Expression.Constant(effects), typeof(List<object>).GetMethod("Add")!,
        Expression.Convert(value, typeof(object))), value).Compile();
}
var sink = EffectSink(TypeFor("IndustryRuntime922+Effect"));
object NewOwner(bool initialize)
{
    var ledger = loadingType.GetConstructors(Members).Single().Invoke([source,Path.Combine(assetsRoot,"catalog"),
        (Func<uint,TrainVehicle?>)(id => id==1 ? car : null), null, null,
        (Action<uint,uint,string,string>)((_,_,major,minor) => messages.Add((major,minor))), map]);
    foreach(var row in water)
        Call(ledger,"BindRuntime922",(int)Get(row,"RecordOffset")!,assetsRoot,sink,(Action)(() => {}),(Action)(() => {}),initialize);
    return ledger;
}
var owner = NewOwner(true);
var policy = TypeFor("IndustryPolicies922");
var command = Enum.Parse(TypeFor("IndustryCommand922"),"Load");
var contextType = TypeFor("IndustryVehicleContext922");
object Context(string trigger) => Activator.CreateInstance(contextType,Members,null,
    [command,trigger,0,true,false,true,0f],null)!;
Require((bool)policy.GetMethod("SupportsStopped",Members)!.Invoke(null,["watertank",Context("out_load0")])! &&
    !(bool)policy.GetMethod("SupportsStopped",Members)!.Invoke(null,["watertank",Context("in_load0")])! &&
    !(bool)policy.GetMethod("SupportsMoving",Members)!.Invoke(null,["watertank",Context("out_load0")])!,
    "Tank accepted a moving or foreign trigger case.");
var plan = Rows(policy.GetMethod("Reports",Members)!.Invoke(null,["watertank",Context("out_load0"),false,true,null])).Single();
Require((string)Get(plan,"Queue")! == "water_out" && Get(plan,"Side")!.ToString()=="Default",
    "Tank report does not use the original water queue and default side.");
uint Tank(object ledger) => (uint)Call(ledger,"QueueQuantity",offset,"water_out")!;
Require(Quantity()==3400 && Tank(owner)==18000,"Source quantities changed.");
Call(owner,"TickIndustry922",offset,0d,0);
Require((bool)Call(owner,"StartReport922",offset,(uint)1,plan,0f,0)!,"Stopped water report was rejected.");
Require(effects.Count==2 && (string)Get(effects[0],"Operation")! == "frame" &&
    (float)Get(effects[0],"Value")! == 1 && (string)Get(effects[1],"Operation")! == "loop",
    "BeginLoad did not start the source spigot.");
Call(owner,"Tick",.099f,1);
Require(Quantity()==3400 && Tank(owner)==18000,"Water transferred before BeginLoad elapsed.");
var saved = Call(owner,"Capture");
car = MakeVehicle(car.Dynamics!.Products!.Capture());
var resumed = NewOwner(false);
Call(resumed,"Restore",saved);
Call(resumed,"Tick",.1f,2);
Require(Quantity()==5100 && Tank(resumed)==16300,"The resumed report did not transfer exactly 1700 water units.");
Require(car.Dynamics!.Products!.Queues.Single(queue=>queue.Name=="load-coal").Quantity==1760,
    "The water-only report changed the coal queue.");
Call(resumed,"Tick",1.099f,3);
Require(messages.Count==0,"Vehicle completed before its inherited loading wait.");
Call(resumed,"Tick",1.1f,4);
Require(messages.Count==0,"Vehicle skipped its zero-delay EndLoad frame.");
Call(resumed,"Tick",1.1f,5);
Require(messages.SequenceEqual(new[]{("Vehicle","LoadComplete")}),"Vehicle missed its original report completion.");
Call(resumed,"Tick",1.1f,6);
Require(Quantity()==5100 && Tank(resumed)==16300 && messages.Count==1,"Report applied twice.");
var spigot = Call(resumed,"Runtime",offset)!;
var clock = Get(spigot,"Animations")!;
var started = Call(clock,"Pose","default","b.r.pipe");
Call(resumed,"TickIndustry922",offset,7d,7);
var opened = Call(clock,"Pose","default","b.r.pipe");
Require(!Equals(started,opened) && effects.Any(row => (string)Get(row,"Operation")! == "sound" &&
    (string)Get(row,"Payload")! == "water"),"The original pipe or its authored water sound event did not move with the actor.");
Call(resumed,"TickIndustry922",offset,14d,8);
Require(effects.Any(row => (string)Get(row,"Operation")! == "sound" &&
    (string)Get(row,"Payload")! == "/water"),"Original water sound stop was lost.");
Call(resumed,"TickIndustry922",offset,19.95d,9);
Require(effects.Any(row => (string)Get(row,"Operation")! == "stop"),"Original animstop did not close its clock.");
Call(resumed,"TickIndustry922",offset,68d,10);
Require(Tank(resumed)==16800 && effects.All(row => (string?)Get(row,"Payload") != "ProcessComplete"),
    "Original inherited water process failed to replenish exactly 500 units.");
File.WriteAllText(Path.Combine(args[1],"result.json"),JsonSerializer.Serialize(new {
    route = "44700:829045:1", offset, stages = new[]{0.1,1.0,0.0}, parts = parts.Length,
    tanks = groups.Length, vehicleWater = Quantity(), tankWater = Tank(resumed), messages, effects
},new JsonSerializerOptions { WriteIndented=true, IncludeFields=true }));
return 0;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidDataException(message);
}
