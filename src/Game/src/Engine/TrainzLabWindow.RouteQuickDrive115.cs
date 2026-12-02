namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BeginRouteQuickDrive115(ShellRoute route)
    {
        // Original3acb64 compares the actual current route and preserves an
        // already entered world's profile, actors, drivers, rules and controls.
        if(_shellLoad is null&&_scene?.Assets.MapId==route.Id&&_sim is not null&&
            _nativeSession is not null&&ReferenceEquals(_nativeSession.World,_sim))
        {SetShellState(ShellStateKind.Driver,"reuse route QuickDrive");return;}
        if (route.ClassicFreeDriveRefusal98 is { } refusal)
        {
            _shellMessage = refusal;
            return;
        }
        BeginShellLoad(route.ClassicFreeDrive98?.Session(route.BrowserOrigin98) ?? RouteQuickDriveSession115(route));
    }
    private static ShellSession RouteQuickDriveSession115(ShellRoute route)=>new()
    {Id="route-quickdrive:"+route.Id,RouteId=route.Id,Name="Quick Drive",SourceIdentity=route.SourceIdentity??"",
        State="playable",Kind="native-route-quickdrive",RouteQuickDrive115=true};
}
