"""Generate the test-only raw Classic scenery game window on the retained host."""
from pathlib import Path
from prepare_highland_turntable_editor_check98 import replace, section

HERE = Path(__file__).resolve().parent


def main():
    source = (HERE / "r717-highland-turntable-editor.generated.cs").read_text(encoding="utf-8")
    source = replace(source, "using TrainzLab.Engine.Surveyor.Native;", "using TrainzLab.Engine.Surveyor.Native;\nusing TrainzLab.Platform;")
    source = replace(source, "Build98ClassicRouteEditorWindowProbe", "Build98ClassicSceneryWindowProbe")
    source = replace(source, section(source, "    private const string Map", "    private const BindingFlags"), "")
    source = replace(source, section(source, "    private sealed record Evidence", "    public static int Main"), "")
    source = replace(source, section(source, "        string assets =", "        string step ="), '''        string assets = Environment.GetEnvironmentVariable("B98_SCENERY_ASSETS")!;
        string fixture = Environment.GetEnvironmentVariable("B98_SCENERY_FIXTURE")!;
        string stage = Environment.GetEnvironmentVariable("BUILD93_PAYLOAD")!;
        string phase = Environment.GetEnvironmentVariable("B98_SCENERY_CASE")!;
        string output = args[1];
        string state = Environment.GetEnvironmentVariable("B98_SCENERY_STATE") ?? Path.Combine(output, "state");
        string assembly = Hash(typeof(TrainzLabWindow).Assembly.Location);
''')
    source = replace(source, section(source, '            Require(phase is', '            AppContext.SetData'), '''            string userData = Path.Combine(state, "UserData");
            string inbox = Path.Combine(userData, "editing", "kuid-inbox");
            Directory.CreateDirectory(inbox);
            if (phase == "prepared-visible")
            {
                string prepared = Path.Combine(fixture, "prepared-folder");
                foreach (string file in Directory.EnumerateFiles(prepared, "*", SearchOption.AllDirectories))
                {
                    string target = Path.Combine(inbox, "prepared scenery", Path.GetRelativePath(prepared, file));
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    File.Copy(file, target);
                }
            }
            else if (phase != "remove-restart") File.Copy(Path.Combine(fixture, "scenery.cdp2"), Path.Combine(inbox, "scenery.cdp2"));
            typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", BindingFlags.Static | BindingFlags.NonPublic)!
                .Invoke(null, [assets, userData]);
            DebugLog.Install();
            DebugLog.StartFile(Path.Combine(output, "logs"));
''')
    source = replace(source, section(source, '            string mapFolder', '        catch (Exception failure)'),
                     (HERE / "Build98ClassicSceneryWindowBody98.cs.txt").read_text(encoding="utf-8") + '        }\n')
    source = replace(source, '                step = name;\n                timer.Restart();',
                     '                step = name;\n                Console.WriteLine("WAIT " + step);\n                timer.Restart();')
    source = replace(source, '                if (timer.Elapsed > TimeSpan.FromSeconds(260))',
                     '                if (timer.Elapsed > TimeSpan.FromSeconds(60))')
    source = replace(source, 'highland-editor-failure.png', 'native-scenery-failure.png')
    source = replace(source, 'phase, step, assets, assembly, descriptor, checks, error,', 'phase, step, assets, assembly, checks, error,')
    source = replace(source, 'Highland Surveyor check', 'Classic scenery check')
    (HERE / "raw-static-scenery-window.generated.cs").write_text(source, encoding="utf-8")


if __name__ == "__main__":
    main()
