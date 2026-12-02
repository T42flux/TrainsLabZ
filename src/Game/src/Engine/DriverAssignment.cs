using System.Text.Json;
namespace TrainzLab.Engine;

/// <summary>Original DriverSetupRule instance data. Command properties remain
/// intact even when their compiled consumer is not supported.</summary>
public sealed class DriverCommandState
{
    public string Kuid { get; set; }="";
    public string Label { get; set; }="";
    public string? Icon { get; set; }
    public JsonElement Properties { get; set; }
}
public sealed class DriverAssignment
{
    internal const int MaxQueuedCommands98 = 4096;
    public string? InstanceKey { get; set; }
    public bool SourceVmOwned { get; set; }
    /// <summary>The admitted embedded GS actor; distinct from the world's
    /// driver-list ordinal and from the asset KUID. Historical saves lack it.</summary>
    public uint? NativeScriptIdentity {get;set;}
    /// <summary>Original DriverCharacter string property at +c4. Null preserves
    /// the absent field in historical saves; an explicit empty string is None.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? OwnerPlayer { get; set; }
    public bool AlertIcon { get; set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public string IdentityKey=>InstanceKey??Kuid;
    public string Name { get; set; }="";
    public string Kuid { get; set; }="";
    public string Portrait { get; set; }="hud_driver_andrew.png";
    public string? VehicleKey { get; set; }
    public List<DriverCommandState> Commands { get; set; }=new();
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string[]? AllowedCommandAssets98 { get; set; }
    // The original DriverScript stream retains the list and omits the live flag.
    [System.Text.Json.Serialization.JsonIgnore]
    internal bool CommandFilterActive98 { get; set; }
    internal bool CommandAvailable98(string asset) => !CommandFilterActive98 ||
        AllowedCommandAssets98?.Contains(asset, StringComparer.Ordinal) == true;
    public int Index { get; set; }
    public bool Repeat { get; set; }
    public bool Running { get; set; }
    public double? WaitUntil { get; set; }
    public string? Refusal { get; set; }
    public static void LoadSource(TrainSim sim,string path)
    {
        if(!File.Exists(path))return;
        using var doc=JsonDocument.Parse(File.ReadAllText(path));
        if(!doc.RootElement.TryGetProperty("semantics",out var sem)||!sem.TryGetProperty("rules",out var rules))return;
        foreach(var rule in rules.EnumerateArray())
        {
            if(!rule.TryGetProperty("instance",out var instance)||!instance.TryGetProperty("drivers",out var drivers))continue;
            foreach(var d in drivers.EnumerateObject())
            {
                var val=d.Value;
                if(val.ValueKind!=JsonValueKind.Object||!val.TryGetProperty("vehicle",out var vehicle))continue;
                string vname=Scalar(vehicle);
                var train=sim.Trains.FirstOrDefault(t=>t.Vehicles.Any(v=>v.Name==vname));
                if(train is null)continue;
                var assignment=new DriverAssignment {
                    VehicleKey=train.Vehicles.Single(v=>v.Name==vname).SourceKey,
                    Name=val.TryGetProperty("name",out var name)?Scalar(name):"Driver",
                    Kuid=val.TryGetProperty("driver",out var kuid)?Scalar(kuid):""};
                if(val.TryGetProperty("driver-commands",out var commands))
                {
                    var list=commands.TryGetProperty("drivercommands",out var nested)?nested:commands;
                    assignment.Repeat=(list.TryGetProperty("drivercommands.repeat",out var repeat)||list.TryGetProperty("repeat",out repeat))&&Number(repeat)!=0;
                    foreach(var item in list.EnumerateObject().Where(p=>int.TryParse(p.Name,out _)).OrderBy(p=>int.Parse(p.Name)))
                    {
                        var command=item.Value;
                        string key=command.TryGetProperty("command",out var c)?Scalar(c):"";
                        JsonElement props=command.TryGetProperty("properties",out var p)?p.Clone():JsonSerializer.SerializeToElement(new {});
                        assignment.Commands.Add(new DriverCommandState {Kuid=key,Properties=props,Label=Label(key,props)});
                    }
                }
                // Native queues are displayed immediately. Execution requires a
                // supported command consumer and an explicit Start request.
                train.Driver=assignment;
            }
        }
    }
    public static string Scalar(JsonElement e)=>e.ValueKind==JsonValueKind.Object&&e.TryGetProperty("kuid",out var k)?Scalar(k):e.ValueKind==JsonValueKind.Array?e.GetArrayLength()>0?Scalar(e[0]):"":e.ValueKind==JsonValueKind.String?e.GetString()??"":e.ToString();
    public static double Number(JsonElement e)=>double.TryParse(Scalar(e),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var n)?n:0;
    public static string Label(string key,JsonElement props)
    {
        if (key == HaltTrain98.Asset) return HaltTrain98.MenuLabel;
        string n=key.Contains("-3:10149")?"Navigate to":key.Contains("-3:10090")?"Wait":key.Contains("-3:10082")?"Decouple":key.Contains("-3:10081")?"Couple":key.Contains("-3:10083")?"Run Around":"Command "+key;
        if(props.ValueKind==JsonValueKind.Object)
            foreach(var p in props.EnumerateObject())if(p.Name is "trackmarkname" or "vehiclename" or "timetowait")return n+" "+Scalar(p.Value);
        return n;
    }
    public void Validate()
    {
        NativeDriverPlayerOwner78.ValidateOwner(OwnerPlayer);
        if(NativeScriptIdentity is 0 or uint.MaxValue||NativeScriptIdentity is not null&&!SourceVmOwned||
           AllowedCommandAssets98 is { } allowed && (allowed.Length > 4096 ||
               allowed.Distinct(StringComparer.Ordinal).Count() != allowed.Length || allowed.Any(string.IsNullOrEmpty)) ||
           Commands is null||Index<0||Index>Commands.Count||Commands.Count>MaxQueuedCommands98||
           Name is null||Name.Length>256||Kuid is null||Kuid.Length>256||InstanceKey?.Length>256||
           WaitUntil is double w&&(!double.IsFinite(w)||w<0)||
           Commands.Any(c=>c is null||c.Kuid is null||c.Kuid.Length>256||c.Label is null||c.Label.Length>1024))
            throw new InvalidDataException("Invalid saved driver queue");
        if(Portrait is null||!Portrait.StartsWith("hud_driver_",StringComparison.Ordinal)||Path.GetFileName(Portrait)!=Portrait)
            throw new InvalidDataException("Invalid saved driver portrait");
    }
}
