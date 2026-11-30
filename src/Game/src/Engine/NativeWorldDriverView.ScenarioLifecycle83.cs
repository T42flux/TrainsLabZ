namespace TrainzLab.Engine;

public sealed partial class NativeWorldDriverView
{
    // DriverView+2b0 owns its HUD; a replacement world gets a replacement HUD.
    internal SourceScenarioLifecycle83Coordinator ScenarioLifecycle83 {get;}=new(new());
    internal bool ScenarioCloseRequested83 {get;private set;}
    internal int ScenarioCloseRequests83 {get;private set;}

    // Original6ffaf4 first sets the actual window's idempotent +149 flag.
    // Desktop Shell retirement is deferred until the current native stack ends.
    internal void RequestScenarioClose83()
    {
        if(!Present)throw new InvalidOperationException("The actual DriverView is absent.");
        if(ScenarioCloseRequested83)return;
        ScenarioCloseRequested83=true;ScenarioCloseRequests83++;
    }
}
