using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private sealed record DirectDriverMenu83(string Label,string? Kuid=null,JsonElement Properties=default,
        DirectDriverMenu83[]? Children=null,bool Available=true);
    private long inProcessDriverMenuGeneration83,inProcessDriverDragGeneration83;
    private DirectDriverMenu83[]? inProcessDriverMenu83;
    private DriverAssignment? inProcessDriverMenuDriver83,inProcessDriverDragDriver83;
    private DriverCommandState? inProcessDriverMenuCursor83,inProcessDriverDraggedCommand83;
    private Dictionary<string,JsonElement>? inProcessCommandSource83;

    private IReadOnlyDictionary<string,JsonElement> CommandSourceInProcess83()
    {
        if(inProcessCommandSource83 is not null)return inProcessCommandSource83;
        return inProcessCommandSource83=LoadInProcessCommandSource83();
    }
    private Dictionary<string,JsonElement> LoadInProcessCommandSource83()
    {
        string path=Path.GetFullPath(Path.Combine(compiledSignalMapDir83,"..","..","backend","script-assets-v1.json"));
        using var document=JsonDocument.Parse(File.ReadAllBytes(path));
        if(document.RootElement.GetProperty("schema").GetString()!="original-script-assets/1")throw new InvalidDataException("Unknown original command source catalog.");
        var records=new Dictionary<string,JsonElement>(StringComparer.Ordinal);
        foreach(var group in document.RootElement.GetProperty("assets").EnumerateObject()
            .Select(p=>p.Value).GroupBy(r=>r.GetProperty("kuid").GetString()!,StringComparer.Ordinal))
            records[group.Key]=group.OrderByDescending(r=>r.GetProperty("revision").GetInt32()).First().Clone();
        string additional = Path.Combine(Path.GetDirectoryName(path)!, "halt-train-source98.json");
        if (File.Exists(additional))
        {
            byte[] bytes = TrainzLab.Assets.PreparedLocalVehicleStore98.Read(additional, 8 * 1024,
                "79e269a8eebb9aba482c30fb7659520281ad28600d72aa16ededbe1318141afa");
            using var halt = JsonDocument.Parse(bytes);
            var row = halt.RootElement;
            if (row.GetProperty("kuid").GetString() != HaltTrain98.Asset ||
                row.GetProperty("revision").GetInt32() != 0 ||
                !records.TryAdd(HaltTrain98.Asset, row.Clone()))
                throw new InvalidDataException("Halt Train's original command source is not unique.");
        }
        return records;
    }
    private string CommandStringInProcess83(string kuid,string key)
    {
        if(!CommandSourceInProcess83().TryGetValue(kuid,out var record)||
           !record.GetProperty("config").TryGetProperty("string-table",out var strings)||!strings.TryGetProperty(key,out var value))
            throw new InvalidDataException("Original command localization is absent: "+kuid+"/"+key);
        return value.GetString()??"";
    }
    private object HandleInProcessDriverMenu83(JsonElement request)
    {
        string action=request.GetProperty("action").GetString()??"";
        if(action=="close"){CloseInProcessDriverMenu83();return new{closed=true};}
        if(action=="details")return HandleInProcessVehicleDetails83(request);
        if (action == "drag-cancel")
        {
            if (inProcessDriverDragDriver83 is not { } captured ||
                inProcessDriverDraggedCommand83 is null ||
                request.GetProperty("driver").GetString() != captured.IdentityKey ||
                request.GetProperty("generation").GetInt64() != inProcessDriverDragGeneration83)
                throw new InvalidDataException("Source command drag is no longer current.");
            inProcessDriverDragDriver83 = null;
            inProcessDriverDraggedCommand83 = null;
            return new { dispatched = true };
        }
        var driver=DriverInProcess83(request);
        if(action=="base")
        {
            string operation=request.GetProperty("operation").GetString()??"";
            if(operation=="toggle-repeat")driver.Repeat=!driver.Repeat;
            else if(operation=="stop-schedule")
            {EndInProcessDriverQueue83(driver);driver.Commands.Clear();driver.Index=0;driver.Repeat=false;driver.Running=false;driver.WaitUntil=null;}
            else if(operation=="drive"&&driver.Commands.Count>0)
                DriversInProcess83.Apply("running",ArgumentsInProcess83(new{driver=driver.IdentityKey,running=true}));
            else if(operation=="stop"&&driver.Running)
            {EndInProcessDriverQueue83(driver);DriversInProcess83.Apply("running",ArgumentsInProcess83(new{driver=driver.IdentityKey,running=false}));}
            else if(operation is "drive" or "reverse" or "stop")
                WindowInProcess83("driver-base83",ArgumentsInProcess83(new{driver=driver.IdentityKey,operation}));
            else throw new InvalidDataException("Unknown driver base menu operation: "+operation);
            CloseInProcessDriverMenu83();return new{dispatched=true};
        }
        if(action=="open")
        {
            int? index=request.TryGetProperty("index",out var encoded)&&encoded.ValueKind!=JsonValueKind.Null?encoded.GetInt32():null;
            if(index is <0||index>driver.Commands.Count)throw new InvalidDataException("Driver insertion index is outside the actual queue.");
            var menu=BuildInProcessDriverMenu83(driver);
            CloseInProcessDriverMenu83();inProcessDriverMenu83=menu;inProcessDriverMenuDriver83=driver;
            inProcessDriverMenuCursor83=index is int insertion&&insertion<driver.Commands.Count?driver.Commands[insertion]:null;
            long generation=checked(++inProcessDriverMenuGeneration83);
            return new{generation,items=DescribeInProcessDriverMenu83(menu,[]),state=new{
                runningCommand=inProcessDriverQueueActive83.ContainsKey(driver.IdentityKey),runningQueue=driver.Running,
                queueCount=driver.Commands.Count,repeat=driver.Repeat,vehicle=driver.VehicleKey}};
        }
        if(action=="select")
        {
            if(inProcessDriverMenu83 is null||!ReferenceEquals(driver,inProcessDriverMenuDriver83)||
               request.GetProperty("generation").GetInt64()!=inProcessDriverMenuGeneration83)
                throw new InvalidDataException("Driver command menu no longer belongs to the current driver.");
            int[] path=request.GetProperty("path").EnumerateArray().Select(v=>v.GetInt32()).ToArray();
            if(path.Length is 0 or >16||path.Any(i=>i<0))throw new InvalidDataException("Invalid source menu selection path.");
            var menu=inProcessDriverMenu83;DirectDriverMenu83? row=null;
            for(int depth=0;depth<path.Length;depth++)
            {
                if(path[depth]>=menu.Length)throw new InvalidDataException("Source menu selection is outside its retained items.");
                row=menu[path[depth]];
                if(depth+1<path.Length)menu=row.Children??throw new InvalidDataException("Source menu path crosses a command item.");
            }
            if(row?.Kuid is not string kuid||row.Children is not null||!row.Available)throw new InvalidDataException("Source menu selection does not name a command.");
            int insertion=inProcessDriverMenuCursor83 is null?driver.Commands.Count:
                driver.Commands.FindIndex(c=>ReferenceEquals(c,inProcessDriverMenuCursor83));
            if(insertion<0)throw new InvalidDataException("The retained insertion command was removed while its menu was open.");
            var command=new DriverCommandState{Kuid=kuid,Label=DriverAssignment.Label(kuid,row.Properties),Properties=row.Properties.Clone()};
            if(!driver.CommandAvailable98(kuid))throw new InvalidOperationException("The selected driver does not allow that command.");
            var commandAssets = NativeServiceWorld!.DriverCommandAssets;
            if(!commandAssets.IsInstalled(kuid))throw new InvalidDataException("Selected source command is no longer installed.");
            if (!commandAssets.IsUsed(kuid))
                throw new InvalidOperationException("The selected command is no longer enabled for this session.");
            if (driver.Commands.Count >= DriverAssignment.MaxQueuedCommands98)
                throw new InvalidDataException("The driver command queue is full.");
            if(insertion==0)EndInProcessDriverQueue83(driver);
            bool firstCommand=driver.Commands.Count==0;
            driver.Commands.Insert(insertion,command);driver.Index=0;
            // Native687cfc enables its observer only on the empty-to-nonempty
            // transition. Keep stopped nonempty schedules stopped; actual
            // Begin/Tick/End remains owned by TickInProcessDriverQueues83.
            if(firstCommand)DriversInProcess83.Apply("running",ArgumentsInProcess83(new{driver=driver.IdentityKey,running=true}));
            CloseInProcessDriverMenu83();return new{dispatched=true};
        }
        if(action=="drag-start")
        {
            int index=request.GetProperty("index").GetInt32();
            if(index<0||index>=driver.Commands.Count)throw new InvalidDataException("Dragged source command is outside its actual queue.");
            inProcessDriverDragDriver83=driver;inProcessDriverDraggedCommand83=driver.Commands[index];
            return new{generation=checked(++inProcessDriverDragGeneration83)};
        }
        if(action=="drag-drop")
        {
            if(!ReferenceEquals(driver,inProcessDriverDragDriver83)||inProcessDriverDraggedCommand83 is not{} command||
               request.GetProperty("generation").GetInt64()!=inProcessDriverDragGeneration83)
                throw new InvalidDataException("Source command drag is no longer current.");
            int source=driver.Commands.FindIndex(c=>ReferenceEquals(c,command));
            if(source<0)throw new InvalidDataException("Dragged source command has left its queue.");
            int? destination=request.TryGetProperty("index",out var index)&&index.ValueKind!=JsonValueKind.Null?index.GetInt32():null;
            if(destination is <0||destination>driver.Commands.Count)throw new InvalidDataException("Invalid source command drop insertion index.");
            if(source==0||destination==0)EndInProcessDriverQueue83(driver);
            // Native order-bar copies/inserts before erasing the captured item.
            if(destination is int insert){driver.Commands.Insert(insert,command);if(insert<=source)source++;}
            driver.Commands.RemoveAt(source);driver.Index=0;
            if(driver.Commands.Count==0){driver.Running=false;driver.Repeat=false;}
            inProcessDriverDragDriver83=null;inProcessDriverDraggedCommand83=null;return new{dispatched=true};
        }
        throw new InvalidDataException("Unknown driver command menu action: "+action);
    }
    private void CloseInProcessDriverMenu83()
    {inProcessDriverMenu83=null;inProcessDriverMenuDriver83=null;inProcessDriverMenuCursor83=null;}
    private static object[] DescribeInProcessDriverMenu83(DirectDriverMenu83[] rows,int[] parent)
        =>rows.Select((row,index)=>
        {
            int[] path=[..parent,index];var result=new Dictionary<string,object>{["label"]=row.Label,
                ["kind"]=!row.Available?"unsupported":row.Children is null?"item":"submenu",["path"]=path};
            if(row.Children is{} children)result["items"]=DescribeInProcessDriverMenu83(children,path);
            return (object)result;
        }).ToArray();
    private static DirectDriverMenu83[] SubdivideDriverMenu98(IEnumerable<DirectDriverMenu83> source, bool sort = true)
    {
        var rows = source.Select(row => new SourceMenuItem98<DirectDriverMenu83>(row.Label,row,row.Children is not null)).ToArray();
        static DirectDriverMenu83 Decode(SourceMenuItem98<DirectDriverMenu83> row) =>
            row.Group is { } group ? new(row.Text,Children:group.Select(Decode).ToArray()) : row.Value;
        return SourceMenuSubdivision98.Apply(rows,sort).Select(Decode).ToArray();
    }

    private DirectDriverMenu83[] BuildInProcessDriverMenu83(DriverAssignment driver)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("No driver menu world is bound.");
        var rows=new List<DirectDriverMenu83>();
        object? manager=null;TrainVehicle? located=null;
        if(driver.VehicleKey is{} location&&world.TryCurrentQuickDriveVehicle(location,out var car,out var owner)){located=car;manager=owner;}
        IReadOnlyList<TrainVehicle> members=manager switch{Train train=>train.Vehicles,NativeManagerClone clone=>clone.Members,_=>Array.Empty<TrainVehicle>()};
        DirectDriverMenu83 Leaf(string label,string kuid,object values)=>new(label,kuid,ArgumentsInProcess83(values));
        foreach(string kuid in world.DriverCommandAssets.Used.Where(driver.CommandAvailable98))
        {
            if(!world.DriverCommandAssets.IsInstalled(kuid))throw new InvalidDataException("World menu contains an uninstalled command.");
            switch(kuid)
            {
                case "-3:10090":
                    rows.Add(new(CommandStringInProcess83(kuid,"driver_command_wait_for")+">",Children:
                        new[]{5,10,20,30,60,120,300,600,1800,3600}.Select(seconds=>Leaf(
                            seconds<60?CommandStringInProcess83(kuid,"return_msg_seconds").Replace("$0",seconds.ToString()):
                            seconds==60?CommandStringInProcess83(kuid,"return_msg_one_minute"):
                            seconds==3600?CommandStringInProcess83(kuid,"return_msg_one_hour"):
                            CommandStringInProcess83(kuid,"return_msg_minutes").Replace("$0",(seconds/60).ToString()),kuid,new{timeToWait=(float)seconds})).ToArray()));break;
                case "-3:10076":case "-3:10077":case "-3:10078":case "-3:10083":case "-3:10186":case "66277:80001":
                    string stringKey=kuid switch{"-3:10076"=>"driver_command_load","-3:10077"=>"driver_command_unload",
                        "-3:10078"=>"driver_command_notify","-3:10083"=>"driver_command_runaround","-3:10186"=>"menu-command-item",_=>"menu_command_name"};
                    if(located is not null||kuid=="-3:10186")rows.Add(Leaf(CommandStringInProcess83(kuid,stringKey),kuid,new{}));break;
                case "-3:10082":
                    if(members.Count>1)rows.Add(new(CommandStringInProcess83(kuid,"driver_command_decouple"),Children:
                        SubdivideDriverMenu98(members.Skip(1).Where(c=>c.Name!="")
                            .Select(c=>Leaf(c.Name,kuid,new{vehicleName=c.Name})),sort:false)));break;
                case "-3:10081":
                {
                    if(located is null)break;
                    IEnumerable<IReadOnlyList<TrainVehicle>> consists=world.NativeWorld is { } native
                        ?native.Managers.Select(train=>(IReadOnlyList<TrainVehicle>)train.Members)
                        :world.Trains.Select(train=>(IReadOnlyList<TrainVehicle>)train.Vehicles);
                    var endpoints=consists.Where(train=>train.Count!=0&&!train.Contains(located))
                        .SelectMany(train=>train.Count==1?new[]{train[0]}:new[]{train[0],train[^1]})
                        .Where(vehicle=>vehicle.Name!="").Select(vehicle=>Leaf(vehicle.Name,kuid,new{vehicleName=vehicle.Name})).ToArray();
                    if(endpoints.Length!=0)
                        rows.Add(new(CommandStringInProcess83(kuid,"driver_command_couple"),Children:SubdivideDriverMenu98(endpoints)));
                    break;
                }
                case "-3:10149":case "-3:10209":case "-3:11149":case "-3:11209":
                {
                    if(located is null)break;
                    var names=RouteObjects.Where(o=>o.Kind=="trackmark"&&o.Kuid!="-3:10124")
                        .Select(o=>DirectSessionObjectName83(o.VmKey,o.MapName??o.Name));
                    if(CurrentSession is { Bound:true } profile)
                        names=names.Concat(CurrentNamedProfileObjects15(profile.Id,"trackmark","TrackMark","-1:6131")
                            .Select(marker=>marker.Name));
                    var targets=names.Where(name=>name.Length!=0).Select(name=>new{Name=name}).ToArray();
                    if(targets.Length==0)break;
                    var ungrouped=targets.Where(target=>target.Name.IndexOf('~')<1)
                        .Select(target=>Leaf(target.Name,kuid,new{trackmarkName=target.Name}));
                    var keyed=targets.Where(target=>target.Name.IndexOf('~')>0)
                        .GroupBy(target=>target.Name[..target.Name.IndexOf('~')],StringComparer.Ordinal)
                        .Select(group=>new DirectDriverMenu83(group.Key+" >",Children:group.Select(target=>
                            Leaf(target.Name[(target.Name.IndexOf('~')+1)..],kuid,new{trackmarkName=target.Name})).ToArray()));
                    rows.Add(new(CommandStringInProcess83(kuid,"driver_command_trackmark"),
                        Children:[..SubdivideDriverMenu98(ungrouped),..keyed]));break;
                }
                case "-3:10058":case "-3:11058":
                    // Industry track names and schedules are owned by the same real
                    // placed-industry UI service as loading, never guessed from rails.
                    var provided=WindowInProcess83("driver-industry-menu83",ArgumentsInProcess83(new{kuid,driver=driver.IdentityKey}));
                    var encoded=JsonSerializer.SerializeToElement(provided);
                    foreach(var entry in encoded.GetProperty("items").EnumerateArray())rows.Add(ReadInProcessProvidedMenu83(entry,kuid));break;
                case "57344:80001":
                    if(BuildOriginalTriggerMenu99(driver)is{}triggerMenu)rows.Add(triggerMenu);break;
                case "66277:80005":rows.Add(BuildOriginalUncoupleMenu99(kuid));break;
                case HaltTrain98.Asset:
                    if(located is not null)rows.Add(Leaf(CommandStringInProcess83(kuid,"menu-command-text"),kuid,new{}));
                    break;
                case "131986:1091":
                    if(BuildOriginalUntilTimeMenu99(driver)is{}timeMenu)rows.Add(timeMenu);break;
                default:
                    // Keep the remaining real commands usable. An installed asset
                    // without a bound dynamic menu stays visibly unavailable and
                    // cannot be selected through either the UI or request boundary.
                    string label=kuid;
                    if(CommandSourceInProcess83().TryGetValue(kuid,out var source))
                    {
                        var config=source.GetProperty("config");
                        if(config.TryGetProperty("string-table",out var strings)&&strings.TryGetProperty("menu_command_name",out var menuName))label=menuName.GetString()??kuid;
                        else if(config.TryGetProperty("username",out var username))label=username.GetString()??kuid;
                    }
                    rows.Add(new(label,kuid,Available:false));break;
            }
        }
        return rows.ToArray();
    }
    private static DirectDriverMenu83 ReadInProcessProvidedMenu83(JsonElement row,string kuid)
        =>new(row.GetProperty("label").GetString()??"",row.TryGetProperty("items",out var children)?null:kuid,
            row.TryGetProperty("properties",out var values)?values.Clone():ArgumentsInProcess83(new{}),
            row.TryGetProperty("items",out children)?children.EnumerateArray().Select(c=>ReadInProcessProvidedMenu83(c,kuid)).ToArray():null,
            Available: !row.TryGetProperty("available",out var available) || available.GetBoolean());
}
