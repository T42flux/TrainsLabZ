using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildUiPrecision83Scenario()
    {
        var rows=new List<object>();
        void Step(string label,Action run)=>_shellSteps.Enqueue(new(){Name=label,Run=run,MaxFrames=900});
        void Wait(){int start=0;_shellSteps.Enqueue(new(){Name="paint comparison state",Run=()=>start=_shellFrame,Done=()=>_shellFrame-start>=4,MaxFrames=900});}
        void Capture(string name)
        {
            Wait();
            _shellSteps.Enqueue(new(){Name="capture "+name,Run=()=>_shellPendingCapture=name,Done=()=>_shellPendingCapture is null,MaxFrames=900});
            Step("record "+name,()=>
            {
                bool native=_surfaceRasterLastNative==_surfaceRasterLastPhysical&&!_sceneResolution.IsResampled;
                bool policy=_sceneResolution.Precision==_surfaceRasterPrecision;
                RecordShellCheck(name+" native-sized raster",native,JsonSerializer.Serialize(SurfaceRasterState()));
                RecordShellCheck(name+" requested colour policy",policy,_sceneResolution.Precision.ToString());
                rows.Add(new{name,native,policy,surface=SurfaceRasterState()});
            });
        }
        Step("park pointer for matched comparison",()=>_uiFixturePointer=new Vector2(-1000,-1000));
        Capture("main-menu");
        Step("open original menu dropdown",()=>ShellSyntheticClick("browser-menu"));
        Capture("main-dropdown");
        Step("open settings",()=>ShellSyntheticClick("main-settings"));
        Capture("settings-general");
        Step("show sound tab",()=>_settingsTab=2);Capture("settings-sound");
        Step("show video tab",()=>_settingsTab=3);Capture("settings-video");
        Step("write controlled precision receipt",()=>
        {
            string directory=_options.StateDir??throw new InvalidOperationException("Isolated comparison state required.");
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory,"ui-precision83.json"),JsonSerializer.Serialize(new
            {policy=_surfaceRasterPrecision.ToString(),rows,qualification="Same UI geometry/assets/glyphs; selected framebuffer precision only. Not full original visual acceptance."},new JsonSerializerOptions{WriteIndented=true}));
        });
    }
}
