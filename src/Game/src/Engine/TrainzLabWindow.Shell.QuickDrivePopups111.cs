using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Actual headful Window/host consumers. The welcome helper call below is
    // deliberately labelled as declared input: a populated route is not an
    // original empty-route or derailment producer.
    private void BuildQuickDrivePopups111Scenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Click(string id)=>Step("click "+id,()=>ShellSyntheticClick(id));
        void Check(string name,Func<bool> predicate)=>Step("assert "+name,()=>RecordShellCheck(name,predicate(),
            JsonSerializer.Serialize(new{notice=_driverNotice,help=_quickDriveTipOpen,page=_quickDriveHelpPage111.ToString(),
                nested=QuickDriveNestedOpen111,host=_gslHost?.Status,refusal=_sim?.NativeWorldRefusal})));
        void Capture(string name)=>Step("capture "+name,()=>CaptureUiReference74(name));
        void OpenBook()
        {
            Click("hud-quickdrive");
            Check("book popup precedes QuickDrive main browser",()=>_quickDriveMenuOpen&&!_quickDriveOpen&&_shellControls.Any(c=>c.Id=="quickdrive-menu-entry"));
            Click("quickdrive-menu-entry");
        }
        DriverAssignment? asset=null,created=null;string? retainedActiveDriver=null;
        int actorCount=0,locationIndex=0;bool retainedOnscreenHelp111=false;QuickDriveVehicleRow111? target=null;
        string commandKuid111="",driverQueues111="";bool commandUsed111=false;int routeCount111=0;
        Step("load ordinary British QuickDrive popup world",()=>BeginShellLoad(_shellMenu!.Sessions("british-midlands")
            .Single(s=>s.AuthoredProfileId=="447264-100011")));
        Step("wait actual DriverSetup source completion",done:()=>_shellState==ShellStateKind.Driver&&
            _gslHost?.DirectSessionRuntime83?.Sessions.TryGetValue("447264-100011",out var session)==true&&
            session.Rules.Values.Any(r=>r.ClassName=="DriverSetupRule"&&r.State==CompiledSessionRuleState83.Ended),max:4800);
        Step("pause actual popup world",()=>
        {
            _shellFocus=true;_shellSettings.AutoPauseOnFocusLoss=false;PauseShell("QuickDrive popup111");
            CloseQuickDrive();CloseDriverToolbarMenus();CloseDriverCommandMenu();_driverRosterOpen=false;
            actorCount=_sim!.NativeDrivers.Drivers.Count;retainedActiveDriver=ActiveUiDriver()?.IdentityKey;
            retainedOnscreenHelp111=_quickDriveTipsEnabled;
            asset=_driverCatalog.First(d=>!_sim.NativeDrivers.Drivers.Any(a=>a.SourceVmOwned&&a.Kuid==d.Kuid));
        });
        OpenBook();Click("quick-tab-3");
        Step("scroll to unused original driver Asset",()=>
        {
            var rows=BuildDriverPageRows();int at=rows.FindIndex(r=>r.Driver.Kuid==asset!.Kuid);
            _quickDriveDriversScroll=rows.Take(at).Sum(r=>r.H);LayoutShellControls();
            ShellSyntheticClick("quick-driver-"+at);
            created=_sim!.NativeDrivers.Drivers.Single(d=>d.SourceVmOwned&&d.Kuid==asset!.Kuid);
        });
        Check("driver checkbox creates an unassigned actual actor without stealing active driver",()=>created is{VehicleKey:null}&&
            _sim!.NativeDrivers.Drivers.Count==actorCount+1&&ActiveUiDriver()?.IdentityKey==retainedActiveDriver);
        Step("declare a second real actor for the same source Asset",()=>
        {if(!_gslHost!.CreateDriver(asset!.Kuid,out _,out string? error))throw new InvalidDataException(error);});
        Check("Available Drivers keeps one Asset row for duplicate world actors",()=>BuildDriverPageRows().Count(r=>r.Driver.Kuid==asset!.Kuid)==1&&
            _sim!.NativeDrivers.Drivers.Count(d=>d.SourceVmOwned&&d.Kuid==asset!.Kuid)==2);
        Step("open distinct driver location link",()=>
        {
            var rows=BuildDriverPageRows();int at=rows.FindIndex(r=>r.Driver.Kuid==asset!.Kuid);
            _quickDriveDriversScroll=rows.Take(at).Sum(r=>r.H);LayoutShellControls();
            ShellSyntheticClick("quick-driver-location-"+at);
        });
        Check("location link opens Select Vehicle for the exact source actor",()=>ReferenceEquals(created,_quickDriveVehicleDriver111)&&
            QuickDriveNestedOpen111&&_quickDriveOpen&&_shellControls.All(c=>c.Id.StartsWith("quick-vehicle-")||c.Id.StartsWith("quick-popup-")));
        Capture("quickdrive-select-vehicle111");
        Step("select exact original locomotive location",()=>
        {
            var rows=QuickDriveVehicleRows111();target=rows[0];locationIndex=0;
            ShellSyntheticClick("quick-vehicle-select-"+locationIndex);
        });
        Check("vehicle row assigns exact chosen locomotive and releases chooser",()=>created?.VehicleKey==target?.Car.SourceKey&&
            !QuickDriveNestedOpen111&&_quickDriveOpen&&_quickDriveTab==3);
        Step("remove driver using source Asset checkbox",()=>
        {
            var rows=BuildDriverPageRows();int at=rows.FindIndex(r=>r.Driver.Kuid==asset!.Kuid);
            _quickDriveDriversScroll=rows.Take(at).Sum(r=>r.H);LayoutShellControls();ShellSyntheticClick("quick-driver-"+at);
        });
        Check("driver checkbox removes exact world actor and detaches location",()=>_sim!.NativeDrivers.Drivers.Count==actorCount&&
            !_sim.NativeDrivers.Drivers.Any(d=>d.Kuid==asset!.Kuid)&&!_sim.QuickDriveRouteTargets().Any(t=>ReferenceEquals(_sim.QuickDriveRouteDriver(t),created)));
        Click("quick-tab-4");
        Step("toggle actual source command Asset availability",()=>
        {
            var command=BuildCommandPageRows()[0];commandKuid111=command.Kuid;commandUsed111=command.IsUsed;
            driverQueues111=JsonSerializer.Serialize(_sim!.NativeDrivers.Drivers.Select(d=>new{d.IdentityKey,d.Commands}));
            ShellSyntheticClick("quick-command-0");
        });
        Check("command Asset checkbox changes availability without editing driver orders",()=>_sim!.DriverCommandAssets.IsUsed(commandKuid111)!=commandUsed111&&
            JsonSerializer.Serialize(_sim.NativeDrivers.Drivers.Select(d=>new{d.IdentityKey,d.Commands}))==driverQueues111);
        Click("quick-command-0");Check("command Asset availability restores through same source consumer",()=>_sim!.DriverCommandAssets.IsUsed(commandKuid111)==commandUsed111);
        Click("quick-tab-1");
        Step("open actual route-delete confirmation",()=>
        {routeCount111=_sim!.QuickDriveRouteTargets().Count;var row=BuildConsistPageRows().First();ShellSyntheticClick("quick-consist-"+row.Index+"-delete");});
        Check("route-delete popup owns source target and waits for explicit confirmation",()=>QuickDriveDeleteConfirmationOpen&&
            _quickDriveDeletePreview is not null&&_sim!.QuickDriveRouteTargets().Count==routeCount111);
        Capture("quickdrive-delete-confirm111");Click("quick-route-delete-cancel");
        Check("cancel-delete preserves world and parent page",()=>!QuickDriveDeleteConfirmationOpen&&_sim!.QuickDriveRouteTargets().Count==routeCount111&&_quickDriveOpen&&_quickDriveTab==1);
        Step("open existing consist Select driver",()=>
        {var row=BuildConsistPageRows().First();ShellSyntheticClick("quick-consist-"+row.Index+"-driver");});
        Check("Select driver lists actual actors in source order and excludes unused Assets",()=>SelectDriverModalOpen&&
            SelectDriverModalRows.Select(r=>r.Driver.IdentityKey).SequenceEqual(_sim!.NativeDrivers.Drivers.Where(d=>d.SourceVmOwned).Select(d=>d.IdentityKey))&&
            !SelectDriverModalRows.Any(r=>r.Driver.Kuid==asset!.Kuid));
        Capture("quickdrive-select-driver-actors111");Click("select-driver-close");
        Check("closing nested driver picker preserves main Consists page",()=>_quickDriveOpen&&_quickDriveTab==1&&!SelectDriverModalOpen);
        NativeQuickDriveRouteTarget? wagonTarget111=null;DriverAssignment? wagonDriver111=null;string? wagonCar111=null;
        Step("open source driver picker on a real wagon-only consist",()=>
        {
            var row=BuildConsistPageRows().First(r=>r.Vehicles.All(c=>c.Spec.OriginalDccDisabledByte!=0));
            wagonTarget111=row.Target;wagonCar111=row.Vehicles[0].SourceKey;
            _quickDriveConsistsScroll=BuildConsistPageRows().TakeWhile(r=>!ReferenceEquals(r.Target.Manager,row.Target.Manager)).Sum(r=>r.H);
            LayoutShellControls();ShellSyntheticClick("quick-consist-"+row.Index+"-driver");
        });
        Step("select first actual actor after driver-picker layout",()=>
        {
            wagonDriver111=SelectDriverModalRows[0].Driver;ShellSyntheticClick("select-driver-row-0");
        });
        Check("source driver picker falls back to first member for wagon-only consist",()=>wagonDriver111?.VehicleKey==wagonCar111&&
            ReferenceEquals(_sim!.QuickDriveRouteDriver(wagonTarget111!),wagonDriver111)&&!SelectDriverModalOpen);
        Click("quick-tab-2");Click("quick-consist-list-name");
        Check("list-name link opens real installed-list chooser",()=>_quickDriveConsistListOpen111&&QuickDriveConsistListNames111().Length==1&&
            _shellControls.Any(c=>c.Id=="quick-list-select-0"));
        Capture("quickdrive-select-consist-list111");Click("quick-list-select-0");
        Check("selected original list returns to New train with actual templates",()=>!QuickDriveNestedOpen111&&_quickDriveTab==2&&BuildQuickDriveNewTrainRows().Count>0);
        Click("quick-minimize");Check("minimize retains browser without close-help popup",()=>_quickDriveOpen&&_quickDriveMinimized&&!_quickDriveTipOpen);
        Click("quickdrive-restore");Click("quick-close");
        Check("title X closes parent and displays source reopen-help popup",()=>!_quickDriveOpen&&_quickDriveTipOpen&&
            _quickDriveHelpPage111==QuickDriveHelpPage111.Reopen&&_shellControls.All(c=>c.Id.StartsWith("quick-tip-"))&&DriverKeyboardBlocked);
        Capture("quickdrive-reopen-tip111");Click("quick-tip-accept");
        Check("unselected help checkbox permits next later close",()=>!_quickDriveTipOpen&&!_quickDriveHiddenHelp111.Contains(QuickDriveReopenHelpId111));
        OpenBook();Click("quick-ok");
        Check("footer OK also displays reopen-help popup",()=>!_quickDriveOpen&&_quickDriveTipOpen&&_quickDriveHelpPage111==QuickDriveHelpPage111.Reopen);
        Click("quick-tip-toggle");Click("quick-tip-close");
        Check("checked Don't show again saves the independent reopen-help ID",()=>!_quickDriveTipOpen&&
            _quickDriveHiddenHelp111.SetEquals(new[]{QuickDriveReopenHelpId111})&&File.Exists(_quickDriveHelpPreferencePath111));
        OpenBook();Click("quick-close");Check("suppressed reopen-help stays closed",()=>!_quickDriveOpen&&!_quickDriveTipOpen);
        Step("declared placement-help input on actual Window",()=>{OpenQuickDriveOptions();ShowQuickDrivePlacementHelp111(false);});
        Check("placement welcome and next instruction retain shared source ID",()=>_quickDriveTipOpen&&_quickDriveHelpPage111==QuickDriveHelpPage111.Welcome&&
            _quickDriveHelpQueue111.Count==1&&QuickDriveHelpId111==QuickDrivePlacementHelpId111);
        Step("repeat exact source help requests while welcome remains active",()=>ShowQuickDrivePlacementHelp111(false));
        Check("native queue law preserves active help and deduplicates pending source pages",()=>_quickDriveHelpPage111==QuickDriveHelpPage111.Welcome&&
            _quickDriveHelpQueue111.Count==1);
        Capture("quickdrive-placement-welcome111");Click("quick-tip-accept");
        Check("placement welcome arrow advances to the missing directions page",()=>_quickDriveTipOpen&&_quickDriveHelpPage111==QuickDriveHelpPage111.Placement&&
            _quickDriveHelpQueue111.Count==0&&_quickDriveOpen);
        Capture("quickdrive-placement-directions111");Click("quick-tip-accept");
        Check("last instruction acceptance returns parent ownership",()=>!_quickDriveTipOpen&&_quickDriveOpen);
        Step("repeat declared placement-help input",()=>ShowQuickDrivePlacementHelp111(false));
        Click("quick-tip-toggle");Click("quick-tip-close");
        Check("shared suppression ID skips both queued placement-help pages",()=>!_quickDriveTipOpen&&_quickDriveHelpQueue111.Count==0&&
            _quickDriveHiddenHelp111.Contains(QuickDrivePlacementHelpId111));
        Step("source popup preference independent reread",()=>
        {
            _quickDriveHiddenHelp111.Clear();_quickDriveHelpPreferencesLoaded111=false;LoadQuickDriveHelpPreferences111();
            RecordShellCheck("stored source help IDs reread without changing onscreen-help setting",_quickDriveHiddenHelp111.Count==2&&_quickDriveTipsEnabled==retainedOnscreenHelp111,null);
            File.WriteAllText(Path.Combine(_options.StateDir??".","quickdrive-popups111.json"),JsonSerializer.Serialize(new{
                schema="actual-quickdrive-popups111/1",actorCount,asset=asset!.Kuid,selectedVehicle=target!.Car.SourceKey,
                helpIds=_quickDriveHiddenHelp111.OrderBy(x=>x).ToArray(),
                qualification="Actual headful Window and source host on British Free Drive; all clicks use ordinary ShellSyntheticClick callback consumers. Placement welcome explicitly declared on a populated route, not natural empty-route/derailment proof. Installed local catalogue exposes one original SurveyorList. Captures alone are not original raster acceptance."},new JsonSerializerOptions{WriteIndented=true}));
        });
    }
}
