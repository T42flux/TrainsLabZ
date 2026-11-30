using OpenTK.Mathematics;
using OpenTK.Windowing.Common;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildWindowLifecycle83Scenario(bool driver=false)
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=2400)=>
            _shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Check(string name,bool ok,string? detail=null)=>RecordShellCheck(name,ok,detail);
        double minimizedAt=0;int minimizeUpdates=0;
        Vector2i? reference=null;Vector2i size=default;
        (float X,float Y,float W,float H)[] before=[];
        Step("retain the ordinary menu before zero-sized layout",()=>
        {
            _browserSaved=_browserExtraContent78=_browserPopup=false;
            SetShellState(ShellStateKind.MainMenu,"window-lifecycle83");ResetSimulatorMenuTransition83();LayoutShellControls();
            reference=_shellReferenceSize;size=ClientSize;
            before=Enumerable.Range(0,5).Select(i=>MenuTileRect(i,ShellUiW,ShellUiH)).ToArray();
            Check("ordinary menu has five finite positive tile rectangles",before.All(r=>float.IsFinite(r.X)&&float.IsFinite(r.Y)&&r.W>0&&r.H>0));
            foreach(var extent in new[]{new Vector2i(0,0),new Vector2i(1600,0),new Vector2i(0,763)})
            {
                _shellReferenceSize=extent;LayoutShellControls();
                Check($"transient {extent.X}x{extent.Y} has no stale clickable controls",_shellControls.Count==0);
            }
            Check("sub-source-pixel and zero-height tile queries are empty",MenuTileRect(0,1600,0)==default&&MenuTileRect(0,1600,1)==default&&MenuTileRect(0,0,763)==default);
            _shellReferenceSize=reference;LayoutShellControls();
            Check("restored ordinary tile geometry is exact",before.SequenceEqual(Enumerable.Range(0,5).Select(i=>MenuTileRect(i,ShellUiW,ShellUiH)))&&_shellControls.Count(c=>c.Id.StartsWith("main-"))==5);
        });
        Step("minimize the actual native window",()=>
        {
            minimizedAt=_shellWall.Elapsed.TotalSeconds;WindowState=WindowState.Minimized;
        },()=>
        {
            minimizeUpdates++;
            if(_shellWall.Elapsed.TotalSeconds-minimizedAt<.3)return false;
            Check("actual minimized window continues safe shell updates",WindowState==WindowState.Minimized&&minimizeUpdates>1);
            WindowState=WindowState.Normal;ClientSize=size;return true;
        });
        Step("restore actual native window and its live actions",()=>
        {
            LayoutShellControls();
            Check("actual window restores positive client dimensions",ClientSize==size&&ClientSize.X>0&&ClientSize.Y>0);
            Check("actual restore preserves all five tile actions",_shellControls.Count(c=>c.Id.StartsWith("main-"))==5);
            Check("actual restored menu rectangles equal before",before.SequenceEqual(Enumerable.Range(0,5).Select(i=>MenuTileRect(i,ShellUiW,ShellUiH))));
        },()=>ClientSize.X>0&&ClientSize.Y>0);
        if(!driver)return;
        Step("load the actual Driver world for minimize/restore",()=>
            BeginShellLoad(_shellMenu!.Sessions(_options.MapId??"british-midlands").First()));
        Step("wait for ordinary Driver frame samples",done:()=>
            _shellState==ShellStateKind.Driver&&_performanceWall.Elapsed.TotalSeconds>=2&&_performanceRecent.Count>0,max:24000);
        Step("verify blank diagnostics and minimize actual Driver",()=>
        {
            Check("blank frame and geometry diagnostics stay disabled",_framePacingDirectory83 is null&&_geometryCacheCheckPath83 is null&&_framePacingSamples83 is null);
            Check("ordinary Driver renders past the first performance sample",_performanceRecent.Count>0&&_nativeSession is{Suspended:false});
            minimizedAt=_shellWall.Elapsed.TotalSeconds;WindowState=WindowState.Minimized;
        },()=>
        {
            if(_shellWall.Elapsed.TotalSeconds-minimizedAt<.3)return false;
            Check("actual Driver remains open while minimized",WindowState==WindowState.Minimized&&_nativeSession is{Suspended:false});
            WindowState=WindowState.Normal;ClientSize=size;minimizedAt=_shellWall.Elapsed.TotalSeconds;return true;
        });
        Step("verify ordinary Driver continues after restore",()=>
        {
            Check("actual Driver restores its drawable viewport",ClientSize==size&&ClientSize.X>0&&ClientSize.Y>0);
            Check("restored Driver continues native simulation and sampling",_shellState==ShellStateKind.Driver&&_nativeSession is{Suspended:false}&&_performanceRecent.Count>0);
        },()=>_shellWall.Elapsed.TotalSeconds-minimizedAt>=1);
    }
}
