"""Reuse the dialog and window paths from the normal Classic Edit Route probe."""
from pathlib import Path
from prepare_r710_classic_drive_checks98 import ACTIVATION, replace

HERE = Path(__file__).resolve().parent


def section(text, first, end):
    start = text.index(first)
    return text[start:text.index(end, start)]


def main():
    source = (HERE / "Build98ClassicRouteEditorWindowProbe.cs").read_text(encoding="utf-8-sig")
    source = replace(source, "using OpenTK.Graphics.OpenGL4;", "using OpenTK.Graphics.OpenGL4;\nusing OpenTK.Mathematics;")
    source = replace(source, '    private const string Layer = "Highland route edit review\\0";', '    private const string Layer = "Highland turntable review\\0";')
    source = replace(source, section(source, '    private const string Locomotive', '    private const BindingFlags'), '')
    source = replace(source, section(source, '    private sealed record Evidence', '    public static int Main'),
                     '    private sealed record Evidence(int Process, string Assembly, string Descriptor, string Envelope, string Manifest, string Parts);\n\n')
    source = replace(source, section(source, '        byte[] originalTrainBank', '        string step'),
                     '        string assembly = Hash(typeof(TrainzLabWindow).Assembly.Location);\n'
                     '        string evidencePath = Path.Combine(state, "highland-turntables-check.json");\n')
    source = replace(source, section(source, '            Require(phase is', '            AppContext.SetData'),
                     '            Require(phase is "write" or "reopen", "Use write or reopen.");\n'
                     '            Require(File.Exists(evidencePath) == (phase == "reopen"), "Use the preceding private test state.");\n')
    source = replace(source, '            window = new TrainzLabWindow', '            using var activation = new StockActivationGuard();\n            window = new TrainzLabWindow')
    source = replace(source, '            Call(window, "OnLoad");', '            Call(window, "OnLoad");\n            RequireBackground();')
    source = replace(source, '                GLFW.PollEvents();', '                GLFW.PollEvents();\n                RequireBackground();')
    source = replace(source, section(source, '            void RecordMenu', '            Until("Main Menu'), '')
    source = replace(source, section(source, '            if (phase == "resume-driver")', '        catch (Exception failure)'),
                     (HERE / "Build98HighlandTurntableEditorBody98.cs.txt").read_text(encoding="utf-8") + '        }\n')
    source = replace(source, '    private static void Show(TrainzLabWindow window)',
                     ACTIVATION + '    [DllImport("user32.dll")]\n'
                     '    private static extern uint GetWindowThreadProcessId(nint window, out uint process);\n'
                     '    private static void Show(TrainzLabWindow window)')
    source = replace(source, '        Require(handle != 0, "Cannot find the owned test window.");',
                     '        Require(handle != 0 && GetWindowThreadProcessId(handle, out uint owner) != 0 &&\n'
                     '            owner == Environment.ProcessId, "Cannot find the owned test window.");\n'
                     '        ProtectStockWindow(handle);')
    source = replace(source, section(source, '    private static int Headless', '    private static object? Get'), '')
    source = replace(source, section(source, '    private static (string manager, string[] cars) TrainMembers', '    private static void Require(bool'), '')
    (HERE / "r717-highland-turntable-editor.generated.cs").write_text('#nullable enable\n' + source, encoding="utf-8")


if __name__ == '__main__':
    main()
