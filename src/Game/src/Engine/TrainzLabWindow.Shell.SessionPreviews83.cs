using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildSessionPreviews83Scenario()
    {
        var rows=new List<object>();
        Directory.CreateDirectory(_options.StateDir!);
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        Step("open actual Routes tile",()=>ShellSyntheticClick("main-routes"),()=>_shellState==ShellStateKind.Routes);
        foreach(var route in _shellMenu!.Routes)
        {
            var selectedRoute=route;
            Step("select actual route "+route.Id,()=>{LayoutShellControls();ShellSyntheticClick("route-"+selectedRoute.Id);});
            Step("open actual Sessions page "+route.Id,()=>{LayoutShellControls();ShellSyntheticClick("routes-sessions");});
            foreach(var session in _shellMenu.Sessions(route.Id))
            {
                var selected=session;
                Step("select actual session preview "+session.Id,()=>{LayoutShellControls();ShellSyntheticClick("session-"+selected.Id);});
                Step("capture selected session "+session.Id,()=>
                {
                    string expected="session_preview83_"+selected.Id+".png";
                    CaptureUiReference74("session-preview83-"+selected.Id);
                    RecordShellCheck("actual session selection owns its source preview "+selected.Id,
                        _browserSession?.Id==selected.Id&&_browserPreviewDrawn83==expected&&Art(expected) is not null,
                        $"selected={_browserSession?.Id}; drawn={_browserPreviewDrawn83}; art={Art(expected) is not null}");
                    rows.Add(new{selected.Id,selected.Name,selected.SourceIdentity,preview=_browserPreviewDrawn83});
                });
            }
            Step("back to Routes from "+route.Id,()=>{LayoutShellControls();ShellSyntheticClick("sessions-back");});
        }
        Step("retain source preview browser receipt",()=>
            File.WriteAllText(Path.Combine(_options.StateDir!,"session-previews83.json"),JsonSerializer.Serialize(new{
                rows,registeredOriginalImages=_sessionPreviews83.Count,qualification="Actual native browser row callbacks and production reference-FBO painter; original JA CRC/source-image identity checked separately."},new JsonSerializerOptions{WriteIndented=true})));
    }
}
