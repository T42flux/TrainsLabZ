"""Prepare nonactivating copies of the existing Classic Driver checks."""
import argparse
from pathlib import Path

from regression_window_layout98 import STOCK_FOREGROUND_CHECK, WINDOW_ACTIVATION_PROTECTION


HERE = Path(__file__).resolve().parent
ACTIVATION = WINDOW_ACTIVATION_PROTECTION.replace("Surveyor", "Stock") + STOCK_FOREGROUND_CHECK


def replace(source, old, new):
    if source.count(old) != 1:
        raise ValueError(f"Expected one match for {old!r}")
    return source.replace(old, new)


def highland():
    source = (HERE / "Build98ClassicLocalFreeDriveWindowProbe.cs").read_text(encoding="utf-8-sig")
    source = replace(source, "            window = new TrainzLabWindow(new EngineOptions",
                     "            using var activation = new StockActivationGuard();\n"
                     "            window = new TrainzLabWindow(new EngineOptions")
    source = replace(source, '            Call(window, "OnLoad");',
                     '            Call(window, "OnLoad");\n            RequireBackground();')
    source = replace(source, "    private static void Show(TrainzLabWindow window)",
                     ACTIVATION + "\n"
                     '    [DllImport("user32.dll")]\n'
                     "    private static extern uint GetWindowThreadProcessId(nint window, out uint process);\n"
                     "    private static void Show(TrainzLabWindow window)")
    return replace(source, "        int half = (work.Right - work.Left) / 2;",
                   '        Require(GetWindowThreadProcessId(handle, out uint owner) != 0 && owner == Environment.ProcessId,\n'
                   '            "Cannot locate the owned test window process.");\n'
                   "        ProtectStockWindow(handle);\n"
                   "        int half = (work.Right - work.Left) / 2;")


NORTHBAY_ENTRY = '''
static class NorthbayFreeDriveCheck98
{
    static int Main(string[] args)
    {
        string payload = Environment.GetEnvironmentVariable("BUILD93_PAYLOAD")!;
        string fixture = Environment.GetEnvironmentVariable("B98_NORTHBAY_DRIVER_FIXTURE")!;
        string vehicle = Environment.GetEnvironmentVariable("B98_GARRATT_PACKAGE")!;
        AppContext.SetData("APP_CONTEXT_BASE_DIRECTORY", payload + Path.DirectorySeparatorChar);
        string native = Path.Combine(payload, "runtimes", "win-x64", "native");
        Environment.SetEnvironmentVariable("PATH", native + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"));
        _ = NativeLibrary.Load(Path.Combine(native, "glfw3.dll"));
        DebugLog.StartFile(Path.Combine(args[1], "logs"));
        try { Build98NorthbayDriverWindowProbe.Run(fixture, args[1], vehicle); return 0; }
        catch (Exception failure) { Console.Error.WriteLine(failure); return 1; }
    }
}

'''

NORTHBAY_COLD_RESUME = '''
            if (cold)
            {
                step = "Verify the exact Northbay writer checkpoint in a new process";
                var expected = JsonSerializer.Deserialize<ColdEvidence>(File.ReadAllBytes(evidencePath))!;
                Require(expected.Process != Environment.ProcessId && expected.Assembly == Hash(typeof(TrainzLabWindow).Assembly.Location) &&
                    expected.Sha == Hash(expected.Save), "Cold resume must use the exact r710 writer bytes in a new process.");
                Click("main-saved");
                Until("Single isolated Northbay save row", () => Control("saved-row-0") is not null);
                Click("saved-row-0");
                Click("saved-resume");
                Until("Cold Northbay Driver resumes from Saved Sessions", () => State() == "Paused" &&
                    Get(window, "_lastShellRestoreSucceeded83") is true);
                var (coldWorld, coldScene, restoredNative, _) = Owners();
                var coldTrain = coldWorld.Trains.Single();
                var coldCar = coldTrain.Vehicles.Single();
                var coldTrigger = restoredNative.TrackTriggers?.Capture().Windows.SingleOrDefault(row => row.RouteId == Trigger);
                Require(restoredNative.Origin == NativeNormalSessionOrigin.Restored &&
                    coldScene.Assets.RouteQuickDrive115?.Hash == expected.RouteHash && coldCar.SourceKey == expected.Vehicle &&
                    coldCar.Spec.Traincar == Garratt && coldCar.Spec.Engine?.Sha256 == Engine &&
                    coldCar.SourceGeometry?.Coordinate == expected.Coordinate && coldTrain.Driver?.IdentityKey == expected.Driver &&
                    coldWorld.SourceTrackGraph!.TryJunction(Switch, out var coldPoint) &&
                    coldPoint.Control.Direction.ToString() == expected.Branch && coldTrigger?.Identity.ToString() == expected.Trigger &&
                    Hash(expected.Save) == expected.Sha,
                    "Cold process changed the Northbay checkpoint, Garratt, crew, source coordinate, junction, or trigger.");
                Check("New process restores the exact Northbay DCC checkpoint", new { expected.Process,
                    readerProcess = Environment.ProcessId, expected.Sha, expected.Coordinate, expected.Vehicle,
                    expected.Driver, expected.Branch, expected.Trigger });
                Call(window, "ResumeShell", "Northbay cold continuation");
                DriveBeforeCheckpoint(coldCar, "Restored Northbay DCC moves the Garratt from its saved coordinate");
                Write(true, null);
                return;
            }
'''

NORTHBAY_MOVE = '''
            void DriveBeforeCheckpoint(TrainVehicle vehicle, string label)
            {
                Until("Northbay manual DCC control is active", () => Get(window, "PlayerDrivingInputAllowed93") is true &&
                    Control("hud-dcc") is { } dcc && Get(dcc, "Enabled") is true);
                var before = vehicle.SourceGeometry!.Coordinate;
                Call(window, "SetDriverDcc", .4f);
                Require(Get(window, "_driverDcc") is float dial && dial == .4f, "Northbay DCC refused the fixture input.");
                bool Moved() => vehicle.SourceGeometry?.Coordinate is { } active &&
                    (active.Edge != before.Edge || MathF.Abs(active.Distance - before.Distance) >= .25f);
                for (int frames = 0; frames < 240 && !Moved(); frames++) Pump();
                Require(Moved(), $"Northbay Garratt did not move from {before} within eight simulated seconds.");
                Call(window, "SetDriverDcc", 0f);
                Check(label, new { before, after = vehicle.SourceGeometry!.Coordinate });
            }
'''


NORTHBAY_COLD_FRAME = '''
                Click("hud-camera");
                Until("Driver Camera views offers Chase view", () => Control("hud-view-1") is not null);
                Click("hud-view-1");
                Until("Chase view shows the restored Garratt", () => Get(window, "_driverCameraMode") is "Chase view" &&
                    Get(window, "DriverMapVisible") is false);
                Pump();
                GL.ReadBuffer(ReadBufferMode.Front);
                try { Call(window, "SaveScreenshot", Environment.GetEnvironmentVariable("B98_CLASSIC_FREE_DRIVE_INSPECT")!); }
                finally { GL.ReadBuffer(ReadBufferMode.Back); }
'''


def northbay(capture=False):
    master = (HERE / "Build98RouteGeometryFramesR558.generated.cs").read_text(encoding="utf-8-sig")
    imports, rest = master.split("static class FunctionalWindowLayout98", 1)
    layout, _ = rest.split("static class Build98LocalAddonsProbe", 1)
    layout = "static class FunctionalWindowLayout98" + layout
    layout = replace(layout, "    public static void Show", ACTIVATION + "\n    public static void Show")
    layout = replace(layout, "        int half =", "        ProtectStockWindow(handle);\n        int half =")
    _, source = master.split("internal static class Build98NorthbayDriverWindowProbe", 1)
    source, _ = source.split("internal static class Build98HighlandDriverWindowProbe", 1)
    source = "internal static class Build98NorthbayDriverWindowProbe" + source
    source = replace(source, "    internal static void Run", '''    private sealed record ColdEvidence(int Process, string Assembly, string Save, string Sha, string RouteHash,
        NativeTrackCoordinate Coordinate, string Vehicle, string Driver, string Branch, string Trigger);

    internal static void Run''')
    source = replace(source, '        string state = Path.Combine(output, "northbay-driver-state");', '''        string state = Environment.GetEnvironmentVariable("B98_NORTHBAY_DRIVER_STATE")!;
        string evidencePath = Path.Combine(state, "northbay-driver-checkpoint.json");
        bool cold = Environment.GetEnvironmentVariable("B98_CLASSIC_FREE_DRIVE_PHASE") == "resume";''')
    source = replace(source, '!Directory.Exists(state) && Hash(Path.Combine(originalGarratt, "vehicle.json"))',
                     '(cold ? File.Exists(evidencePath) : !Directory.Exists(state)) && Hash(Path.Combine(originalGarratt, "vehicle.json"))')
    source = replace(source, '            if (package is not null)\n', '''            if (cold)
                Require(Hash(Path.Combine(installed, "vehicle.json")) == GarrattManifest, "Cold state lost the exact Garratt.");
            else if (package is not null)
''')
    source = replace(source, "            window = new TrainzLabWindow(new EngineOptions",
                     "            using var activation = new FunctionalWindowLayout98.StockActivationGuard();\n"
                     "            window = new TrainzLabWindow(new EngineOptions")
    source = replace(source, '            Call(window, "OnLoad");',
                     '            Call(window, "OnLoad");\n            FunctionalWindowLayout98.RequireBackground();')
    menu = '            Until("Main Menu Routes control", () => State() == "MainMenu" && Control("main-routes") is not null);'
    resume = NORTHBAY_COLD_RESUME
    if capture:
        resume = replace(resume, "                Write(true, null);", NORTHBAY_COLD_FRAME + "                Write(true, null);")
    source = replace(source, menu, NORTHBAY_MOVE + "\n" + menu + resume)
    native_save = '            step = "Save through the ordinary Driver Save Game dialog";'
    source = replace(source, native_save,
                     '            DriveBeforeCheckpoint(car, "Northbay Free Drive DCC moves the Garratt before Save Game");\n\n' + native_save)
    menu_reopen = '            step = "Return to Main Menu and open Saved Sessions";'
    source = replace(source, menu_reopen, '''            var continuation = new ColdEvidence(Environment.ProcessId, Hash(typeof(TrainzLabWindow).Assembly.Location),
                save, saveSha, route.Hash, savedCoordinate, vehicleKey, driverKey, requested.ToString(), savedTrigger.Identity.ToString());
            File.WriteAllBytes(evidencePath, JsonSerializer.SerializeToUtf8Bytes(continuation));

''' + menu_reopen)
    return imports + layout + NORTHBAY_ENTRY + source


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    parser.add_argument("--northbay", action="store_true")
    parser.add_argument("--capture", action="store_true", help="Capture a cold Northbay Driver frame to the inspection path")
    args = parser.parse_args()
    if args.capture and not args.northbay:
        parser.error("Highland already supports B98_CLASSIC_FREE_DRIVE_INSPECT")
    source = northbay(args.capture) if args.northbay else highland()
    with args.output.open("x", encoding="utf-8") as stream:
        stream.write(source)
