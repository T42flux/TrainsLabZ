using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildQuickDrivePlacementScenario()
    {
        void Step(string name,Action? action=null,Func<bool>? done=null,int max=900)
            =>_shellSteps.Enqueue(new(){Name=name,Run=action,Done=done,MaxFrames=max});
        void Click(string id)=>Step("click "+id,()=>ShellSyntheticClick(id));
        void Capture(string name)=>Step("capture "+name,()=>_shellPendingCapture=name,()=>_shellPendingCapture is null);
        void Check(string name,Func<bool> predicate,Func<string?>? failureDetail=null)=>Step("assert "+name,()=>
        {bool ok=predicate();RecordShellCheck(name,ok,ok?null:failureDetail?.Invoke());});
        int before=0;Train? placed=null;Train? reversed=null;NativeTrackCoordinate placement=default;
        Step("reference-sized viewport",()=>
        {
            WindowState=OpenTK.Windowing.Common.WindowState.Normal;
            WindowBorder=OpenTK.Windowing.Common.WindowBorder.Hidden;
            Location=Vector2i.Zero;
            ClientSize=new Vector2i(3020,1440);
            ShellResize(3020,1440);
        },()=>ClientSize==new Vector2i(3020,1440));
        Step("load native placement route",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
        Step("wait for normal driver",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Click("driver-pause");Click("hud-quickdrive");Click("quickdrive-menu-entry");Click("quick-tab-2");
        Check("New train list has the ten original-query entries",()=>BuildQuickDriveNewTrainRows().Count==10);
        Capture("quickdrive-new-train");Click("quick-newtrain-0");
        Check("source placement dialog owns track input",()=>QuickDrivePlacementCatching&&QuickDrivePlacementOpen);
        Capture("quickdrive-placement-empty");
        Step("declared source-track click through real placement handler",()=>
        {
            before=_sim!.Trains.Count;EnsureQuickDriveSavedConsists();bool found=false;
            var route=_sim.AuthoredGeometry!.Route;
            foreach(var key in route.Source.Links.Keys.OrderByDescending(key=>route.Route.TryLength((int)key,out float len)?len:0))
            {
                if(!route.Route.TryLength((int)key,out float length))continue;
                var coordinate=new NativeTrackCoordinate((int)key,length*.75f,false);
                try{_=NativeQuickDrivePlacement.Prepare(_sim,_scene!.Assets,_quickDrivePlacementConsist!,_quickDriveVehicleTemplates!,coordinate);}
                catch(InvalidDataException){continue;}
                HandleQuickDrivePlacementTrackClick(coordinate);placement=coordinate;found=true;break;
            }
            if(!found)throw new InvalidDataException("No source track accommodates the selected original consist.");
            placed=_quickDriveLastPlacedTrain;
        });
        Check("actual new manager admitted once",()=>placed is not null&&_sim!.Trains.Count==before+1&&!_nativeSession!.Suspended);
        Check("new locomotive gets an unused source driver immediately",()=>placed?.Driver is {} d&&placed.Vehicles.Any(c=>c.Spec.Powered&&c.SourceKey==d.VehicleKey)&&_sim!.Trains.Count(t=>t.Driver?.Kuid==d.Kuid)==1,
            ()=>System.Text.Json.JsonSerializer.Serialize(new{driver=placed?.Driver?.IdentityKey,kuid=placed?.Driver?.Kuid,
                vehicle=placed?.Driver?.VehicleKey,cars=placed?.Vehicles.Select(c=>new{c.SourceKey,c.Spec.Powered}),
                assignments=_sim?.Trains.Select(t=>new{t.ConsistIndex,driver=t.Driver?.IdentityKey,kuid=t.Driver?.Kuid}),
                nativeRefusal=_sim?.NativeWorldRefusal,suspended=_nativeSession?.Suspended}));
        Capture("quickdrive-placement-created");
        Click("quick-placement-reverse");
        Check("reverse retains a wait before replacement",()=>_quickDriveReversePending&&_quickDriveLastPlacedTrain is null);
        Click("driver-pause");
        Step("wait for actual deleted/deadline and reverse replacement",done:()=>!_quickDriveReversePending&&_quickDriveLastPlacedTrain is not null);
        Step("retain reversed native train",()=>reversed=_quickDriveLastPlacedTrain);
        Check("reverse retires previous manager and keeps one assigned replacement",()=>placed is {Consumed:true}&&reversed is {Consumed:false,Driver:not null}&&!ReferenceEquals(placed,reversed)&&!_quickDrivePlacementForward);
        Click("quick-placement-delete");
        Check("delete retires replacement and removes its created driver",()=>reversed is {Consumed:true,Driver:null}&&_quickDriveLastPlacedTrain is null&&_quickDrivePlacementCatching);
        Click("quick-placement-close");
        Check("close waits for compiled OperationsComplete",()=>!_quickDrivePlacementOpen&&_quickDriveReopenPending&&!_quickDriveOpen);
        Step("wait for actual VM completion delivery",done:()=>!_quickDriveReopenPending&&_quickDriveOpen);
        Check("compiled completion reopens QuickDrive",()=>_quickDriveOpen&&_gslHost is {Available:true});
        Step("new placement after completed lifecycle",()=>
        {
            BeginQuickDrivePlacement(BuildQuickDriveNewTrainRows()[0]);
            before=_sim!.Trains.Count;
            HandleQuickDrivePlacementTrackClick(placement);placed=_quickDriveLastPlacedTrain;
        });
        Check("repeated placement admits a fresh native manager",()=>placed is {Consumed:false,Driver:not null}&&_sim!.Trains.Count==before+1,
            ()=>System.Text.Json.JsonSerializer.Serialize(new{before,count=_sim?.Trains.Count,placed=placed?.ConsistIndex,
                consumed=placed?.Consumed,driver=placed?.Driver?.Kuid,open=_quickDrivePlacementOpen,
                catching=_quickDrivePlacementCatching,reversePending=_quickDriveReversePending,
                comment=_quickDrivePlacementComment,notice=_driverNotice,nativeRefusal=_sim?.NativeWorldRefusal,
                suspended=_nativeSession?.Suspended}));
        Click("driver-pause");
        Step("save actual new native world",()=>{if(!SaveShellSession())throw new InvalidDataException(_shellMessage);});
        Step("restore same snapshot through normal menu loader",LoadShellSession);
        Check("restored native world retains new train and driver",()=>_nativeSession is {Suspended:false}&&_sim!.Trains.Count==before+1&&_sim.Trains.Last().Driver is not null,
            ()=>System.Text.Json.JsonSerializer.Serialize(new{before,count=_sim?.Trains.Count,
                lastDriver=_sim?.Trains.LastOrDefault()?.Driver?.Kuid,suspended=_nativeSession?.Suspended,
                nativeRefusal=_sim?.NativeWorldRefusal,message=_shellMessage}));
        Check("restore releases previous placement browser object references",()=>!QuickDrivePlacementOpen&&
            _quickDriveLastPlacedTrain is null&&_quickDriveLastPlacedCars.Count==0&&_quickDriveCreatedDriver is null&&
            !_quickDriveReversePending&&!_quickDriveReopenPending);
        Capture("quickdrive-placement-restored");
    }
}
