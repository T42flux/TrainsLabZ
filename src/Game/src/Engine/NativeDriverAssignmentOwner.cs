using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Engine-thread native driver assignment owner. Every mutation first
/// validates its entire payload; publication has no VM calls or window effects.
/// Original script constructors, queue identities and observers live in the VM.</summary>
public sealed class NativeDriverAssignmentOwner
{
    private readonly TrainSim _world;
    private readonly Dictionary<string,DriverAssignment> _drivers=new(StringComparer.Ordinal);
    private readonly Dictionary<string,DriverAssignment> _catalog=new(StringComparer.Ordinal);
    private Dictionary<string,DriverAssignment>? _windowPool;
    private int _nextInstance;
    private string? _catalogPath;
    internal NativeDriverAssignmentOwner(TrainSim world)=>_world=world;
    public IReadOnlyCollection<DriverAssignment> Drivers=>_drivers.Values;
    internal Action<DriverAssignment,uint,uint>? DriverTrainChanged98 { get; set; }
    internal Action<DriverAssignment>? BeforeDriverLocationChange13 { get; set; }

    private uint DriverTrainIdentity98(string? vehicle)
    {
        if (vehicle is null || !_world.TryCurrentQuickDriveVehicle(vehicle,out _,out var manager)) return 0;
        return manager switch
        {
            Train train => train.NativeIdentity,
            NativeManagerClone clone => clone.ManagerIdentity,
            _ => 0
        };
    }

    public void LoadCatalog(string path)
    {
        if(_catalogPath==path)return;
        byte[] raw=File.ReadAllBytes(path);
        if(!Convert.ToHexString(SHA256.HashData(raw)).Equals("0eef4bf1e8e4e617d3aa60b11819ff6618b028bd53fb4c0e5ced4c2d8ddd40de",StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Original driver asset catalogue changed.");
        using var doc=JsonDocument.Parse(raw);
        foreach(var row in doc.RootElement.GetProperty("drivers").EnumerateArray())
        {
            string key=row.GetProperty("kuid").GetString()!;
            _catalog[key]=new(){Kuid=key,Name=row.GetProperty("name").GetString()!,Portrait=row.GetProperty("portrait").GetString()!};
        }
        _catalogPath=path;
        Reconcile();
    }

    internal void LoadLocalCatalogue98(string? stateDirectory)
    {
        foreach (var row in TrainzLab.Assets.ClassicSourceGroundTextures98.DriverCharacter.ReadLocal(stateDirectory))
            _catalog.TryAdd(row.RuntimeKey, new() { Kuid = row.RuntimeKey, Name = row.Name, Portrait = row.Image });
    }

    internal bool HasDriverAsset98(string key) => _catalog.ContainsKey(key);

    internal string ResolveAuthoredDriver98(JsonElement properties)
    {
        return CompiledSessionProperties83.Find(properties, "driver") is { } identity
            ? ResolveDriverAsset98(identity) : "";
    }

    internal string ResolveDriverAsset98(JsonElement identity)
    {
        string key = CompiledSessionProperties83.Scalar(identity);
        if (identity.ValueKind == JsonValueKind.Object && identity.TryGetProperty("version", out var revision) &&
            uint.TryParse(CompiledSessionProperties83.Scalar(revision), out uint version) && version <= 127)
        {
            string exact = FormattableString.Invariant($"{key}:{version}");
            if (_catalog.ContainsKey(exact)) return exact;
        }
        return key;
    }

    public void BindPool(Dictionary<string,DriverAssignment> pool)
    {_windowPool=pool;foreach(var row in pool.Values)Adopt(row);Reconcile();}
    private void Adopt(DriverAssignment driver)
    {
        string key=driver.IdentityKey;
        if(_drivers.TryGetValue(key,out var prior)&&!ReferenceEquals(prior,driver))
            throw new InvalidDataException("Driver instance identity is duplicated.");
        _drivers[key]=driver;
        _world.RegisterNativeLocalDriver(driver);
        if(driver.InstanceKey is {} instance&&instance.StartsWith("native-driver:",StringComparison.Ordinal)&&
           int.TryParse(instance[14..],out int serial))_nextInstance=Math.Max(_nextInstance,serial);
    }
    private void Reconcile()
    {foreach(var train in _world.Trains)if(train.Driver is {} driver)Adopt(driver);}
    private DriverAssignment Driver(JsonElement args)
    {
        Reconcile();string key=args.GetProperty("driver").GetString()??"";
        return _drivers.GetValueOrDefault(key)??throw new InvalidDataException("Native driver instance no longer exists.");
    }
    private static object Describe(DriverAssignment d)=>new{key=d.IdentityKey,kuid=d.Kuid,name=d.Name,portrait=d.Portrait,
        instanceKey=d.InstanceKey,nativeScriptIdentity=d.NativeScriptIdentity,vehicle=d.VehicleKey,running=d.Running};
    internal void ApplyAuthoredSchedule98(DriverAssignment driver,List<DriverCommandState> incoming,bool repeat,
        DriverScheduleEdit98 mutation,Action endCurrent)
    {
        bool replace=mutation==DriverScheduleEdit98.Replace;
        if(!replace&&incoming.Count==0)
        {
            driver.Repeat=repeat;
            return;
        }
        bool newHead=replace||driver.Commands.Count==0;
        List<DriverCommandState> commands=replace?incoming:[..driver.Commands,..incoming];
        ValidateQueue98(driver,commands,repeat);
        if(newHead)
        {
            endCurrent();
            driver.Index=0;
            driver.WaitUntil=null;
            driver.Refusal=null;
            driver.Running=commands.Count!=0;
        }
        // A tail append preserves the original command objects and their wait state.
        driver.Commands=commands;
        driver.Repeat=repeat;
        driver.SourceVmOwned=true;
    }

    internal void ValidateQueue98(DriverAssignment driver,List<DriverCommandState> commands,bool repeat)
    {
        var candidate=new DriverAssignment{Name=driver.Name,Kuid=driver.Kuid,Portrait=driver.Portrait,Commands=commands,
            InstanceKey=driver.InstanceKey,Repeat=repeat,SourceVmOwned=true};
        candidate.Validate();
        if(commands.Any(c=>!_world.DriverCommandAssets.IsInstalled(c.Kuid)))
            throw new InvalidDataException("Driver queue contains an uninstalled source command asset.");
    }

    public object Apply(string method,JsonElement args)
    {
        if(args.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Native driver arguments must be an object.");
        Reconcile();
        if(method=="gentle-stop")
        {
            if(args.TryGetProperty("nativeIdentity",out var nativeIdentity))
            {
                // The original Train object survives manager-list ordinal
                // changes. Resolve its current canonical graph, including a
                // source split clone, before writing the same native Hold byte.
                var manager=_world.ResolveNativePriorityManager(nativeIdentity.GetUInt32());
                manager.ManagerGraph.State.Hold=1;
                return new{hold=1};
            }
            int index=args.GetProperty("train").GetInt32();
            if(index<0||index>=_world.Trains.Count||_world.Trains[index].Consumed)
                throw new InvalidDataException("Gentle-stop receiver is not a current train.");
            _world.Trains[index].Physics.EngineControls.Graph.State.Hold=1;
            return new{hold=1};
        }
        if(method=="create")
        {
            string kuid=args.GetProperty("kuid").GetString()??"";
            var definition=_catalog.GetValueOrDefault(kuid)??throw new InvalidDataException("Driver asset is not installed.");
            if(_drivers.Count>=4096)throw new InvalidDataException("Native driver instance capacity exceeded.");
            string instance="native-driver:"+checked(_nextInstance+1);
            var created=new DriverAssignment{Kuid=kuid,Name=definition.Name,Portrait=definition.Portrait,
                InstanceKey=instance,SourceVmOwned=true};
            created.Validate();
            _nextInstance++;_drivers.Add(created.IdentityKey,created);_windowPool?.Add(created.IdentityKey,created);
            _world.RegisterNativeLocalDriver(created);
            return Describe(created);
        }
        var driver=Driver(args);
        if(method=="remove")
        {
            foreach(var train in _world.Trains)if(ReferenceEquals(train.Driver,driver))train.Driver=null;
            driver.OwnerPlayer=null;
            driver.VehicleKey=null;driver.Running=false;_drivers.Remove(driver.IdentityKey);_windowPool?.Remove(driver.IdentityKey);
            _world.RemoveNativeLocalDriver(driver);
            return new{removed=true};
        }
        if(method=="name")
        {
            string name=args.GetProperty("name").GetString()??"";
            if(name.Length>256)throw new InvalidDataException("Driver name is too long.");
            driver.Name=name;return Describe(driver);
        }
        if(method=="location")
        {
            string? vehicleKey=args.GetProperty("vehicle").GetString();
            Train? target=null;
            object? manager=null;
            IReadOnlyList<TrainVehicle> members=Array.Empty<TrainVehicle>();
            if(vehicleKey is not null)
            {
                if(!_world.TryCurrentQuickDriveVehicle(vehicleKey,out var vehicle,out manager))
                    throw new InvalidDataException("Driver location is not one current canonical vehicle.");
                target=manager as Train;
                var identity=manager is Train train?train.NativeIdentity:((NativeManagerClone)manager).ManagerIdentity;
                if(!_world.TryQuickDriveRouteMembers(new(_world,manager,identity),out members))
                    throw new InvalidDataException("Driver location manager is no longer current.");
                var permission=_world.VehiclePermission(vehicle);
                if(permission.Active&&!permission.Authorised)throw new InvalidOperationException("Driver location permission was refused.");
            }
            if(driver.VehicleKey==vehicleKey)return Describe(driver);
            uint previous=DriverTrainIdentity98(driver.VehicleKey);
            uint incoming=manager switch { Train train=>train.NativeIdentity,NativeManagerClone clone=>clone.ManagerIdentity,_=>0u };
            var displaced=new List<(DriverAssignment Driver,uint Train)>();
            foreach(var old in _drivers.Values.Where(d=>!ReferenceEquals(d,driver)&&d.VehicleKey is{} key&&members.Any(c=>c.SourceKey==key)))
                displaced.Add((old,DriverTrainIdentity98(old.VehicleKey)));
            if(target?.Driver is {} legacy&&!ReferenceEquals(legacy,driver)&&
                !displaced.Any(item=>ReferenceEquals(item.Driver,legacy)))
                displaced.Add((legacy,DriverTrainIdentity98(legacy.VehicleKey)));

            BeforeDriverLocationChange13?.Invoke(driver);
            foreach(var item in displaced)BeforeDriverLocationChange13?.Invoke(item.Driver);
            foreach(var train in _world.Trains)if(ReferenceEquals(train.Driver,driver))train.Driver=null;
            foreach(var item in displaced){item.Driver.VehicleKey=null;item.Driver.Running=false;}
            driver.VehicleKey=vehicleKey;driver.Running=false;
            if(target is not null)target.Driver=driver;
            _world.RegisterNativeLocalDriver(driver);_world.NativeDriverLocationsChanged();
            foreach (var item in displaced) DriverTrainChanged98?.Invoke(item.Driver,item.Train,0);
            DriverTrainChanged98?.Invoke(driver,previous,incoming);
            return Describe(driver);
        }
        if(method is "commands" or "queue-update")
        {
            var commands=JsonSerializer.Deserialize<List<DriverCommandState>>(args.GetProperty("commands"))??throw new InvalidDataException("No source driver queue.");
            bool repeat=args.GetProperty("repeat").GetBoolean();
            ValidateQueue98(driver,commands,repeat);
            driver.Commands=commands;driver.Index=0;driver.Repeat=repeat;
            if(method=="commands")driver.Running=false;
            driver.WaitUntil=null;
            driver.SourceVmOwned=true;driver.Refusal=null;return Describe(driver);
        }
        if(method=="running")
        {
            bool requested=args.GetProperty("running").GetBoolean();
            if(requested&&driver.Commands.Count==0)return Describe(driver);
            driver.Running=requested;driver.SourceVmOwned=true;return Describe(driver);
        }
        if(method=="alert")
        {driver.AlertIcon=args.GetProperty("alert").GetBoolean();return Describe(driver);}
        throw new InvalidDataException("Unknown native driver mutation: "+method);
    }
}

public sealed partial class TrainSim
{
    private NativeDriverAssignmentOwner? _nativeDrivers;
    public NativeDriverAssignmentOwner NativeDrivers=>_nativeDrivers??=new(this);
}
