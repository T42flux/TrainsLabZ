using System.Text.Json;
using System.Text;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private sealed record DirectMiscCamera83(string? Vehicle,int Mode,bool Interior,int Device,bool Touch);
    private DirectMiscCamera83 directMiscCamera83=new(null,128,false,3,true);
    private string directMiscContext83=Guid.NewGuid().ToString("N");
    private bool directMiscReady83,directMiscOpen83,directMiscUnread83,directMiscDisableProduct83,directMiscResourceObserver83;
    private string? directMiscSelectedProduct83,directMiscHoverVehicle83,directMiscSourceSha83;
    private ulong directMiscGeneration83,directMiscEffectSequence83;
    private long directMiscIconRevision83;
    private List<SourceMiscToolsEffect83> directMiscEffects83=[];
    private List<SourceMiscToolsRow83> directMiscRows83=[];
    private Dictionary<string,string> directMiscStrings83=new(StringComparer.Ordinal),directMiscIcons83=new(StringComparer.Ordinal);
    private SourceResourceBrowser83? directMiscPanel83,directMiscTooltip83;
    private int directMiscNextBrowser83=1000000;
    private bool directMiscWaybills83,directMiscHasBell83,directMiscBellOn83;
    private int directMiscPantographs83;
    private Dictionary<string,(bool Ditch,bool Pantographs)> directMiscCapabilities83=new(StringComparer.Ordinal);

    public void SetInProcessMiscTrainUi83(bool waybillsVisible,bool hasBell,bool bellOn,int pantographStates)
    {
        if((uint)pantographStates>3)throw new ArgumentOutOfRangeException(nameof(pantographStates));
        directMiscWaybills83=waybillsVisible;directMiscHasBell83=hasBell;directMiscBellOn83=bellOn;directMiscPantographs83=pantographStates;
    }

    public void SetInProcessMiscCamera83(string? vehicle,int mode,bool isInterior,int deviceFormFactor=3,bool touchInterface=true)
    {
        if(deviceFormFactor is <1 or >3)throw new ArgumentOutOfRangeException(nameof(deviceFormFactor));
        if(directMiscReady83&&SystemMenu83 is not null&&directMiscCamera83.Vehicle==vehicle&&directMiscCamera83.Mode==mode&&
            directMiscCamera83.Interior==isInterior&&directMiscCamera83.Device==deviceFormFactor&&directMiscCamera83.Touch==touchInterface)return;
        if(mode==1&&directMiscCamera83.Mode!=1)CloseInProcessResourcePanel83(clearObserver:false);
        directMiscCamera83=new(vehicle,mode,isInterior,deviceFormFactor,touchInterface);
        EnsureInProcessMiscTools83();PublishInProcessMiscTools83();
    }
    private void EnsureInProcessMiscTools83()
    {
        if(directMiscReady83)return;
        string path=Path.GetFullPath(Path.Combine(compiledSignalMapDir83,"..","..","backend","script-assets-v1.json"));
        byte[] raw=File.ReadAllBytes(path);using var document=JsonDocument.Parse(raw);
        var record=document.RootElement.GetProperty("assets").GetProperty("447264:1103:0");
        if(record.GetProperty("compiledLibrary").GetProperty("sha256").GetString()!="9879c743d8c8dc2a3775ae4c2528681605ddd698fbb23c99dd18a4ea99af6d35")
            throw new InvalidDataException("Original MiscTools compiled body identity differs.");
        var config=record.GetProperty("config");
        directMiscStrings83=config.GetProperty("string-table").EnumerateObject().ToDictionary(x=>x.Name,x=>x.Value.GetString()!,StringComparer.Ordinal);
        directMiscIcons83=config.GetProperty("kuid-table").EnumerateObject().ToDictionary(x=>x.Name,x=>
            CompiledSessionProperties83.Text(x.Value,"kuid")+":"+CompiledSessionProperties83.Number(x.Value,"version"),StringComparer.Ordinal);
        directMiscSourceSha83=record.GetProperty("compiledLibrary").GetProperty("sha256").GetString();
        string capabilityPath=Path.GetFullPath(Path.Combine(compiledSignalMapDir83,"..","..","catalog","railyard_vehicle_controls78.json"));
        using(var capabilities=JsonDocument.Parse(File.ReadAllBytes(capabilityPath)))
        {
            if(capabilities.RootElement.GetProperty("schema").GetString()!="trainzlab-original-railyard-vehicle-controls/1")
                throw new InvalidDataException("Original train attachment capability catalogue differs.");
            directMiscCapabilities83=capabilities.RootElement.GetProperty("vehicles").EnumerateArray().ToDictionary(
                v=>v.GetProperty("kuid").GetString()!,v=>(v.GetProperty("lights").EnumerateArray().Any(l=>l.GetProperty("kind").GetString()=="ditch"),v.GetProperty("hasPantograph").GetBoolean()),StringComparer.Ordinal);
        }
        directMiscReady83=true;
        miscTools83Context=directMiscContext83;
    }
    private string MiscString83(string key)=>directMiscStrings83.TryGetValue(key,out string? text)?text:throw new InvalidDataException("Absent original MiscTools string: "+key);
    private string MiscIcon83(string key)=>directMiscIcons83.TryGetValue(key,out string? icon)?icon:throw new InvalidDataException("Absent original MiscTools icon: "+key);
    private SourceMiscToolsUiContext83 MiscInput83=>miscTools83Input??throw new InvalidOperationException("No actual four-boolean MiscTools UI context.");
    private void MiscEffect83(string operation,bool? flag=null,int? duration=null)
    {
        if(directMiscEffects83.Count>=1024)throw new InvalidOperationException("Unacknowledged original tools effects exceed1024.");
        directMiscEffects83.Add(new(++directMiscEffectSequence83,operation,flag,duration));
    }
    private void PublishInProcessMiscTools83(long? restoredIconRevision=null)
    {
        directMiscEffects83.RemoveAll(e=>e.Seq<=MiscTools83Applied);
        bool phone=directMiscCamera83.Device==2;
        string icon=MiscIcon83(directMiscUnread83&&!phone?"icon-new-message":phone?"icon-misc-tools-phone":"icon-misc-tools");
        string tip=MiscString83(directMiscUnread83&&!phone?"misc-tools-new-message-tt":"misc-tools-tray-tt");
        if(SystemMenu83 is null||SystemMenu83.Icon!=icon||SystemMenu83.Tooltip!=tip||restoredIconRevision is{}revision&&SystemMenu83.Revision!=revision)
            SystemMenu83=new("447264:1103:0",icon,tip,"Driver_MiscTools",restoredIconRevision??++directMiscIconRevision83,true);
        SystemMenuManaged83=true;miscTools83Context=directMiscContext83;
        MiscTools83State=new(directMiscContext83,true,directMiscGeneration83,directMiscOpen83,
            directMiscOpen83?directMiscRows83.ToArray():[],directMiscEffectSequence83,MiscTools83Applied,directMiscEffects83.ToArray(),
            new(directMiscPanel83 is not null,directMiscPanel83 is not null,directMiscResourceObserver83,directMiscPanel83,directMiscTooltip83));
    }
    private void BuildInProcessMiscMenu83()
    {
        var input=MiscInput83;bool phone=directMiscCamera83.Device==2;directMiscRows83=[];
        void Item(string label,string minor,string icon)=>directMiscRows83.Add(new(directMiscRows83.Count,"item",MiscString83(label),"ClickMenuItem",minor,MiscIcon83(icon)));
        void Separator()=>directMiscRows83.Add(new(directMiscRows83.Count,"separator","",null,null,null));
        Item("tool-instructions-desc","SessionInstructions","icon-tool-instructions");
        if(!phone)Item(directMiscPanel83 is null?"tool-show-commodity-picker-desc":"tool-hide-commodity-picker-desc",
            directMiscPanel83 is null?"CommodityPickerShow":"CommodityPickerHide","icon-tool-commodity-picker");
        if(!directMiscCamera83.Touch)Item(directMiscWaybills83?"tool-hide-waybills-desc":"tool-show-waybills-desc",directMiscWaybills83?"WaybillsHide":"WaybillsShow","icon-tool-waybills");
        // The source train association survives external camera views. Resolve
        // the actual current manager, not a stale application vehicle list or
        // the camera's visible internal/chase mode. Driverless external views
        // retain their short source menu; actual internal association is kept.
        var world=NativeServiceWorld;
        var train=directMiscCamera83.Vehicle is{}key&&
            world?.TryCurrentQuickDriveVehicle(key,out var selectedCar,out var selectedOwner)==true&&
            selectedOwner is Train selectedTrain&&!selectedTrain.Consumed&&
            (directMiscCamera83.Interior||world.DriverOwnerFor(selectedOwner).IsLive())?selectedTrain:null;
        if(train is not null)Item("tool-schedule-desc","Schedule","icon-tool-schedule");
        if(!phone)Item(input.MessageWindowVisible?"tool-hide-message-desc":"tool-show-message-desc",input.MessageWindowVisible?"MessageHide":"MessageShow","icon-tool-message");
        Separator();
        Item(input.JunctionOverlayVisible?"tool-hide-junction-overlay-desc":"tool-show-junction-overlay-desc",
            input.JunctionOverlayVisible?"JunctionOverlayHide":"JunctionOverlayShow","icon-tool-junction-overlay");
        Item(input.Metric?"tool-imperial-mode-desc":"tool-metric-mode-desc",input.Metric?"Imperial":"Metric",input.Metric?"icon-tool-imperial":"icon-tool-metric");
        Separator();
        if(train is not null)BuildInProcessMiscTrainRows83(train,Item,phone);
        // GetMyTrain names the current native manager after a split. A clone
        // has no application Train container; sanding still belongs to its
        // own manager byte and current locomotive member, never clone.Source.
        else if(!phone&&directMiscCamera83.Interior&&directMiscCamera83.Vehicle is{}cloneKey&&
            world?.TryCurrentQuickDriveVehicle(cloneKey,out var cloneCar,out var cloneOwner)==true&&
            cloneOwner is NativeManagerClone clone&&clone.State.Mode==2&&
            (cloneCar.Spec.Powered||clone.Members.Any(member=>member.Spec.Powered)))
        {
            bool sanding=clone.State.Sanding!=0;
            Item(sanding?"tool-sander-off-desc":"tool-sander-on-desc",sanding?"SanderOff":"SanderOn","icon-tool-sander");
        }
        if(!phone)Item(input.DecoupleMode?"tool-disable-decouple-desc":"tool-enable-decouple-desc",input.DecoupleMode?"DecoupleDisable":"DecoupleEnable","icon-tool-decouple");
    }
    private void BuildInProcessMiscTrainRows83(Train train,Action<string,string,string> item,bool phone)
    {
        if(!phone)
        {
            if(train.Headlight)item("tool-headlight-off-desc","HeadlightOff","icon-tool-headlight");
            if(!train.Headlight||train.Highbeam)item("tool-headlight-dim-desc","HeadlightDim","icon-tool-headlight-dim");
            if(!train.Headlight||!train.Highbeam)item("tool-headlight-bright-desc","HeadlightBright","icon-tool-headlight");
        }
        var car=train.Vehicles.FirstOrDefault(c=>c.SourceKey==directMiscCamera83.Vehicle)??train.Vehicles[0];
        bool Has(bool pantographs)=>train.Vehicles.Any(c=>directMiscCapabilities83.TryGetValue(c.Spec.Traincar,out var capability)&&(pantographs?capability.Pantographs:capability.Ditch)||pantographs&&NativeVehicleAnimationModel.TraincarHasPantographs98(c.Spec.Traincar));
        if(Has(false))item(train.DitchFlashing?"tool-ditchlight-off-desc":"tool-ditchlight-on-desc",train.DitchFlashing?"DitchlightOff":"DitchlightOn","icon-tool-ditchlight");
        if(Has(true))
        {
            item((directMiscPantographs83&1)!=0?"tool-pantograph-front-lower-desc":"tool-pantograph-front-raise-desc",(directMiscPantographs83&1)!=0?"PantographFrontLower":"PantographFrontRaise","icon-tool-pantograph");
            item((directMiscPantographs83&2)!=0?"tool-pantograph-rear-lower-desc":"tool-pantograph-rear-raise-desc",(directMiscPantographs83&2)!=0?"PantographRearLower":"PantographRearRaise","icon-tool-pantograph");
        }
        var locomotive=car.Spec.Powered?car:train.Vehicles.FirstOrDefault(c=>c.Spec.Powered);
        if(locomotive is not null&&!phone&&train.Physics.EngineControls.Graph.State.Mode==2)
        {
            bool sanding=train.Physics.EngineControls.Graph.State.Sanding!=0;
            item(sanding?"tool-sander-off-desc":"tool-sander-on-desc",sanding?"SanderOff":"SanderOn","icon-tool-sander");
        }
        if(!phone)item("tool-horn-desc","Horn","icon-tool-horn");
        if(directMiscHasBell83)item(directMiscBellOn83?"tool-bell-off-desc":"tool-bell-on-desc",directMiscBellOn83?"BellOff":"BellOn","icon-tool-bell");
        item("tool-reverse-train-facing-desc","ReverseTrainFacing","icon-tool-reverse-train-facing");
        if(locomotive?.Spec.Engine?.Kind=="steam-engine")item("tool-shovel-coal-desc","ShovelCoal","icon-tool-shovel-coal");
    }
    private void CloseInProcessMiscMenu83()
    {if(!directMiscOpen83)return;directMiscOpen83=false;directMiscRows83=[];directMiscGeneration83++;}
    private void ObserveInProcessMiscEvent83(CompiledRuleEvent83 message)
    {
        if(!directMiscReady83)return;
        if(message.Major=="Interface-Event"&&message.Minor=="New-Driver-Message"&&directMiscCamera83.Device!=2&&miscTools83Input is{MessageWindowVisible:false})
        {directMiscUnread83=true;MiscEffect83("blink",duration:11);PublishInProcessMiscTools83();}
        if(message.Major=="Camera"&&message.Minor=="Internal-View")
        {CloseInProcessResourcePanel83(clearObserver:false);PublishInProcessMiscTools83();}
    }
    private void ApplyInProcessMiscMenuItem83(string action)
    {
        var input=MiscInput83;
        switch(action)
        {
            case "WaybillsShow":ShowWaybills98(true);return;
            case "WaybillsHide":ShowWaybills98(false);return;
            case "CommodityPickerShow":if(directMiscPanel83 is null)CreateInProcessResourcePanel83();return;
            case "CommodityPickerHide":CloseInProcessResourcePanel83();return;
            case "DecoupleEnable":case "DecoupleDisable":MiscEffect83("decoupleMode",action=="DecoupleEnable");return;
            case "JunctionOverlayShow":case "JunctionOverlayHide":MiscEffect83("junctionOverlayVisible",action=="JunctionOverlayShow");return;
            case "Metric":case "Imperial":MiscEffect83("metric",action=="Metric");return;
            case "MessageShow":case "MessageHide":
                MiscEffect83("messageWindowVisible",action=="MessageShow");directMiscUnread83=false;MiscEffect83("blink",duration:0);return;
            case "Schedule":ToggleInProcessTrainSchedule83(directMiscCamera83.Vehicle??throw new InvalidOperationException("Schedule has no actual selected vehicle."));return;
            case "SessionInstructions":
                if(directBrowserSequenceId83 is{}id)ChangeDirectBrowser83(id,v=>v with{Visible=!v.Visible});
                compiledSessions83?.Deliver(new(0,0,0,"Interface-Event","Toggle-Session-Help"));return;
            default:
                _=(InProcessWindowRequest83??throw new InvalidOperationException("No actual UI/native owner is bound for MiscTools "+action))(
                    "misc-tools83-effect",JsonSerializer.SerializeToElement(new{operation=action,vehicle=directMiscCamera83.Vehicle}));return;
        }
    }

    internal object HandleInProcessMiscTools83(JsonElement request)
    {
        EnsureInProcessMiscTools83();
        if(request.TryGetProperty("misc_tools83",out var values)&&values.ValueKind==JsonValueKind.Object)
            miscTools83Input=new(values.GetProperty("messageWindowVisible").GetBoolean(),values.GetProperty("junctionOverlayVisible").GetBoolean(),values.GetProperty("metric").GetBoolean(),values.GetProperty("decoupleMode").GetBoolean());
        string action=request.GetProperty("action").GetString()??"";
        if(action!="snapshot"&&request.GetProperty("context").GetString()!=directMiscContext83)throw new InvalidDataException("MiscTools input belongs to a different native UI context.");
        if(action.StartsWith("resource-",StringComparison.Ordinal))ApplyInProcessResourceInput83(action,request);
        else if(action=="click")
        {
            _=MiscInput83;
            if(directMiscOpen83)CloseInProcessMiscMenu83();
            else{BuildInProcessMiscMenu83();directMiscOpen83=true;directMiscGeneration83++;}
        }
        else if(action is "select" or "close")
        {
            if(!directMiscOpen83||request.GetProperty("generation").GetUInt64()!=directMiscGeneration83)throw new InvalidDataException("Original MiscTools menu generation is stale.");
            if(action=="select")
            {
                int index=request.GetProperty("index").GetInt32();
                if(index<0||index>=directMiscRows83.Count||directMiscRows83[index].Kind!="item")throw new InvalidDataException("Original MiscTools item is absent or a separator.");
                ApplyInProcessMiscMenuItem83(directMiscRows83[index].Minor!);
            }
            CloseInProcessMiscMenu83();
        }
        else if(action!="snapshot")throw new InvalidDataException("Unknown original MiscTools action "+action);
        PublishInProcessMiscTools83();return new{miscTools83=WriteDirectMiscTools83(),sourceSystemMenuManaged83=SystemMenuManaged83,sourceSystemMenu83=SystemMenu83};
    }
    private object WriteDirectMiscTools83()
    {
        var s=MiscTools83State!;
        static object? Page(SourceResourceBrowser83? p)=>p is null?null:new{id=p.Id,version=p.Version,role=p.Role,visible=p.Visible,rect=p.Rect,style=p.Style,
            closeEnabled=p.CloseEnabled,scrollEnabled=p.ScrollEnabled,html=p.Html,images=p.Images,links=p.Links};
        var r=s.ResourcePanel!;
        return new{context=s.Context,managed=s.Managed,generation=s.Generation,open=s.Open,
            rows=s.Rows.Select(x=>new{index=x.Index,kind=x.Kind,label=x.Label,major=x.Major,minor=x.Minor,icon=x.Icon}),
            effectSequence=s.EffectSequence,effectAck=s.EffectAck,effects=s.Effects.Select(x=>new{seq=x.Seq,operation=x.Operation,value=(object?)x.Flag??x.Duration}),
            resourcePanel83=new{open=r.Open,filtersVisible=r.FiltersVisible,targetObserver=r.TargetObserver,panel=Page(r.Panel),tooltip=Page(r.Tooltip)}};
    }
}
