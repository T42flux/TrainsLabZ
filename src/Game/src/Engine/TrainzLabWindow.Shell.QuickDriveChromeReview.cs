using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Positive flow through the live layout/pointer consumers. Numeric targets
    // are independent source-alpha measurements of the original 19-38-08
    // native frame, not the implementation constants repeated as expected data.
    private void BuildQuickDriveChromeReviewScenario(
        Action<string,Action?,Func<bool>?,int> stepRaw,
        Action<string> click,Action<string> capture,
        Action<string,Func<bool>,Func<string>?> assertRaw,
        Action<int,string> waitFrames,
        Action<ShellStateKind,string,int> waitState)
    {
        void Step(string label,Action? run=null)=>stepRaw(label,run,null,900);
        void Assert(string label,Func<bool> check)=>assertRaw(label,check,null);
        UiControl? Control(string id)=>_shellControls.FirstOrDefault(c=>c.Id==id);
        bool Box(string id,float nativeX,float nativeY,float nativeSize)
        {
            UiControl? c=Control(id);if(c is null)return false;
            float s=ShellUiH/1440f;
            float x=ShellUiW*.0116f+(nativeX-35f)*s;
            float y=ShellUiH*.0882f+(nativeY-127f)*s;
            return MathF.Abs(c.X-x)<=1f && MathF.Abs(c.Y-y)<=1f &&
                MathF.Abs(c.W-nativeSize*s)<=1f && MathF.Abs(c.H-c.W)<.01f;
        }
        bool NativeFrameBox83(string id,float px,float py,float pw,float ph)
        {
            UiControl? c=Control(id);if(c is null)return false;
            var(x,y,s)=QuickDriveBounds(ShellUiW,ShellUiH);float d=s*2.4f;
            return MathF.Abs(c.X-(x+px*d))<.01f&&MathF.Abs(c.Y-(y+py*d))<.01f&&
                MathF.Abs(c.W-pw*d)<.01f&&MathF.Abs(c.H-ph*d)<.01f;
        }
        void Pointer(string id,bool down)
        {
            UiControl c=Control(id)??throw new InvalidOperationException(id+" missing");
            _uiFixturePointer=new(c.X+c.W*.5f,c.Y+c.H*.5f);
            _uiFixtureDown=down;_uiPressedControl=down?id:null;
        }
        string toggledAsset111="";int toggledCount111=0;
        void ClearPointer(){_uiFixturePointer=null;_uiFixtureDown=null;_uiPressedControl=null;}
        void Capture(string name)
        {
            capture(name);
            Step("capture source-sized "+name,()=>CaptureUiReference74(name+"-reference83"));
        }
        void OpenFromBook()
        {
            // The legacy scenario Click helper automatically enters the book
            // menu. Use its raw input consumer to verify both real stages.
            Step("open genuine book dropdown",()=>ShellSyntheticClick("hud-quickdrive"));
            Assert("book opens only its QuickDrive entry before the window",()=>
                _quickDriveMenuOpen&&!_quickDriveOpen&&Control("quickdrive-menu-entry")is not null);
            click("quickdrive-menu-entry");
        }

        Step("load QuickDrive chrome route",()=>BeginShellLoad(
            _shellMenu!.Sessions("outback-australia").First()));
        waitState(ShellStateKind.Driver,"QuickDrive chrome",4800);
        OpenFromBook();waitFrames(3,"original chrome");
        Assert("QuickDrive close uses executed original hit cell546,4 /21x28",
            ()=>NativeFrameBox83("quick-close",546,4,21,28));
        Assert("QuickDrive minimize uses executed original hit cell516,4 /23x28",
            ()=>NativeFrameBox83("quick-minimize",516,4,23,28));
        Assert("QuickDrive confirm agrees with original native 1299,1335 / 67px",
            ()=>Box("quick-ok",1299,1335,67));
        Assert("QuickDrive owns input while the scene continues",
            ()=>_quickDriveOpen&&DriverKeyboardBlocked&&GameInputActive);
        Capture("quickdrive-chrome-idle");
        Step("hover original confirm",()=>Pointer("quick-ok",false));
        waitFrames(2,"confirm over");Capture("quickdrive-chrome-confirm-over");
        Step("press original confirm without release",()=>Pointer("quick-ok",true));
        waitFrames(2,"confirm down");Capture("quickdrive-chrome-confirm-down");
        Assert("holding confirm has not prematurely closed the dialog",()=>_quickDriveOpen);
        Step("clear confirm hold",ClearPointer);
        click("quick-tab-3");waitFrames(2,"driver roster feedback");
        Assert("driver rows are hit only and remain inside the scroll view",()=>
        {
            var rows=_shellControls.Where(c=>c.Id.StartsWith("quick-driver-",StringComparison.Ordinal)&&
                !c.Id.Contains("scroll",StringComparison.Ordinal)).ToArray();
            var(x,y,s)=QuickDriveBounds(ShellUiW,ShellUiH);
            return rows.Length>0&&rows.All(c=>c.HitOnly&&c.Y>=y+158*s-.1f&&
                c.Y+c.H<=y+1140*s+.1f);
        });
        Step("hover first roster row",()=>Pointer("quick-driver-0",false));
        waitFrames(2,"roster feedback behind ink");Capture("quickdrive-chrome-driver-over");
        Step("clear roster pointer",ClearPointer);
        Step("retain actual first driver Asset usage",()=>{toggledAsset111=BuildDriverPageRows()[0].Driver.Kuid;
            toggledCount111=_sim!.NativeDrivers.Drivers.Count(d=>d.SourceVmOwned&&d.Kuid==toggledAsset111);});
        click("quick-driver-0");waitFrames(2,"driver Asset toggle");
        Assert("roster click toggles exact source driver Asset",()=>_sim!.NativeDrivers.Drivers.Count(d=>d.SourceVmOwned&&d.Kuid==toggledAsset111)==(toggledCount111==0?1:0));
        click("quick-tab-4");waitFrames(2,"command checklist");
        Step("scroll command checklist by a partial row",()=>_quickDriveCommandsScroll=43f);
        waitFrames(2,"partially clipped command row");
        Assert("command controls and ink cannot leak beyond the list viewport",()=>
        {
            var rows=_shellControls.Where(c=>c.Id.StartsWith("quick-command-",StringComparison.Ordinal)&&
                !c.Id.Contains("scroll",StringComparison.Ordinal)).ToArray();
            var(x,y,s)=QuickDriveBounds(ShellUiW,ShellUiH);
            return rows.Length>0&&rows.All(c=>c.HitOnly&&c.Y>=y+158*s-.1f&&
                c.Y+c.H<=y+1140*s+.1f);
        });
        Step("hover command row",()=>Pointer("quick-command-0",false));
        waitFrames(2,"command feedback behind ink");Capture("quickdrive-chrome-command-over");
        Step("clear command pointer",ClearPointer);
        click("quick-minimize");waitFrames(2,"collapsed QuickDrive");
        Assert("minimize retains the window and exposes the original on-bar restore entry",
            ()=>_quickDriveOpen&&_quickDriveMinimized&&Control("quickdrive-restore") is not null&&
                !_shellControls.Any(c=>c.Id.StartsWith("quick-tab-",StringComparison.Ordinal)||c.Id=="quick-ok"));
        Capture("quickdrive-chrome-minimized");
        click("quickdrive-restore");waitFrames(2,"restored QuickDrive");
        Assert("restoring retains the selected page",()=>!_quickDriveMinimized&&_quickDriveTab==4);
        click("quick-ok");waitFrames(2,"commands page confirm");
        Assert("Commands confirm closes parent and source reopen help owns input",
            ()=>!_quickDriveOpen&&_quickDriveTipOpen&&DriverKeyboardBlocked);
        click("quick-tip-accept");waitFrames(2,"source reopen-help acceptance");
        Assert("source reopen-help acceptance returns HUD ownership",
            ()=>!_quickDriveTipOpen&&!DriverKeyboardBlocked);
        OpenFromBook();click("quick-tab-1");
        click("quick-consist-0-driver");
        waitFrames(2,"Select driver chrome");
        Assert("Select driver has native60/59px title controls and sole modal ownership",()=>
        {
            var (x,y)=SelectDriverModalOrigin(ShellUiW,ShellUiH);float s=ShellUiH/1440f;
            UiControl? close=Control("select-driver-close"),min=Control("select-driver-minimize");
            return close is not null&&min is not null&&
                MathF.Abs(close.X-(x+817*s))<.1f&&MathF.Abs(close.Y-(y+5*s))<.1f&&
                MathF.Abs(close.W-60*s)<.1f&&MathF.Abs(min.X-(x+750*s))<.1f&&
                MathF.Abs(min.Y-(y+3*s))<.1f&&MathF.Abs(min.W-59*s)<.1f&&
                _shellControls.All(c=>c.Id.StartsWith("select-driver-",StringComparison.Ordinal));
        });
        Capture("quickdrive-select-driver-chrome");
        click("select-driver-minimize");waitFrames(2,"Select driver minimized");
        Assert("Select driver minimizes without losing target or closing parent",()=>
            SelectDriverModalOpen&&SelectDriverModalTargetIndex==0&&_quickDriveOpen&&
            _selectDriverMinimized&&_shellControls.Count==2&&SelectDriverRenderedRows==0);
        Capture("quickdrive-select-driver-minimized");
        click("select-driver-minimize");waitFrames(2,"Select driver restored");
        Assert("Select driver restore recovers live rows",()=>
            !_selectDriverMinimized&&SelectDriverRenderedRows>0&&Control("select-driver-row-0") is not null);
        click("select-driver-close");waitFrames(2,"Select driver closes");
        Assert("closing Select driver preserves its parent page",()=>!SelectDriverModalOpen&&_quickDriveOpen&&_quickDriveTab==1);
        click("quick-close");waitFrames(2,"title close");
        Assert("title close releases QuickDrive",()=>!_quickDriveOpen);
        Step("clear chrome fixture",ClearPointer);
    }
}
