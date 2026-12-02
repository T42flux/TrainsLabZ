"""Run a novel raw text consist through the existing visible Surveyor acceptance."""

import argparse
import json
from pathlib import Path

from prepare_r710_classic_drive_checks98 import ACTIVATION, HERE, replace


def replace_span(source, start, end, new):
    first = source.index(start)
    last = source.index(end, first)
    return replace(source, source[first:last], new)


STARTUP = r'''
            string inbox = Path.Combine(state, "UserData", "editing", "kuid-inbox");
            Directory.CreateDirectory(inbox);
            string rawFixture = Environment.GetEnvironmentVariable("B98_RAW_CONSIST_FIXTURE")!;
            string providers = Environment.GetEnvironmentVariable("B98_CLASSIC_TEXT_CONSIST_PROVIDERS")!;
            string assets = Environment.GetEnvironmentVariable("B98_PASSIVE_TRACKSIDE_ASSETS")!;
            string formation = Path.Combine(rawFixture, "formation");
            foreach (string provider in new[] { "8123456-403171-2.tlkuid", "8123456-403174-2.tlkuid" })
                File.Copy(Path.Combine(providers, provider), Path.Combine(inbox, provider));
            foreach (string source in Directory.GetFiles(formation, "*", SearchOption.AllDirectories))
            {
                string dest = Path.Combine(inbox, "formation", Path.GetRelativePath(formation, source));
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                File.Copy(source, dest);
            }
            var startup = typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", BindingFlags.NonPublic | BindingFlags.Static)!;
            startup.Invoke(null, [assets, state]);
'''

INVENTORY_AND_ROUTE = r'''
            string originalFolder = Path.Combine(state, "UserData", "editing", "classic-source-imports");
            check("Ordinary Windows startup imports the raw text formation once and archives its exact source",
                sourceRows.All(row => packageInventory.Find(Key(row)).Count == 1) &&
                !Directory.Exists(Path.Combine(state, "UserData", "editing", "kuid-inbox", "formation")) &&
                Directory.GetFiles(originalFolder, "config.txt", SearchOption.AllDirectories).Any(path =>
                    File.ReadAllBytes(path).SequenceEqual(File.ReadAllBytes(Path.Combine(rawFixture, "formation", "config.txt")))),
                string.Join(", ", packageInventory.Rows.Select(row => row.Kuid)));

            TapHost("main-routes");
            Until(() => State() == "Routes" && HostControl("route-outback-australia") is not null);
            TapHost("route-outback-australia");
'''


def generate(verify_driver_audio=False):
    source = (HERE / "r713-raw-classic-consists-window.generated.cs").read_text(encoding="utf-8-sig")
    source = replace_span(source, '            check("Normal Windows startup imported',
                          '            TapHost("browser-edit");', INVENTORY_AND_ROUTE.lstrip("\n"))
    source = replace_span(source, '            string inbox = Path.Combine(state, "UserData", "editing", "kuid-inbox");',
                          "            DebugLog.Install();", STARTUP.lstrip("\n"))
    source = replace(source, "both exact authored names", "the exact authored name")
    source = replace(source, "both formations survive readback", "all six cars survive readback")
    source = replace(source, "four powered diesels and two wagons", "three powered diesels and three wagons")
    source = replace(source, 'car.SourceGeometry is not null) == 4 &&', 'car.SourceGeometry is not null) == 3 &&')
    source = replace(source, 'car.SourceGeometry is not null) == 2,', 'car.SourceGeometry is not null) == 3,')
    source = replace(source, '            Call(window, "StartDriverFromSurveyor96");',
                     '            TapHost("editor-host:sv93-driver");')
    if verify_driver_audio:
        source = replace(source, '            return;\n        }\n        if (Environment.GetEnvironmentVariable("B98_FIND_STOCK_WORLD_ORIGIN")', r'''            Pump(12);
            var nativeFrameRefusals = DebugLog.Snapshot().Where(row =>
                (row.Source + ": " + row.Message).Contains("native-world: frame refused", StringComparison.Ordinal)).ToArray();
            check("Driver advances the expected roster without a native frame refusal", nativeFrameRefusals.Length == 0,
                string.Join(" | ", nativeFrameRefusals.Select(row => row.Message)));
            return;
        }
        if (Environment.GetEnvironmentVariable("B98_FIND_STOCK_WORLD_ORIGIN")''')
    source = replace(source, '                Call(window, "CaptureUiReference74", "raw-classic-consists-surveyor-list-" + picked.Count);\n', "")
    source = replace(source, ".Where(span => span.Length > 120f)", ".Where(span => span.Length > 160f)")
    source = replace(source, "    public static void Show(TrainzLabWindow window)",
                     ACTIVATION.replace("private static void RequireBackground", "public static void RequireBackground") +
                     "\n    public static void Show(TrainzLabWindow window)")
    source = replace(source, 'Slot is "left" or "right";', 'Slot is "left" or "right" or "center";')
    source = replace(source, "        int half = (work.Right - work.Left) / 2;",
                     "        ProtectStockWindow(handle);\n        int half = (work.Right - work.Left) / 2;")
    source = replace(source, '        int x = work.Left + (Slot == "right" ? half : 0) + 12;',
                     '        int x = work.Left + (Slot == "right" ? half : Slot == "center" ? half / 2 : 0) + 12;')
    source = replace(source, "        int pickerRequests = 0;\n        var window = owned = new TrainzLabWindow(new EngineOptions",
                     "        int pickerRequests = 0;\n"
                     "        using var activation = new FunctionalWindowLayout98.StockActivationGuard();\n"
                     "        var window = owned = new TrainzLabWindow(new EngineOptions")
    return replace(source, "                if (pollHost) GLFW.PollEvents();\n"
                   "                if (!FunctionalWindowLayout98.Enabled && !window.IsFocused) window.Focus();",
                   "                if (pollHost) GLFW.PollEvents();\n"
                   "                FunctionalWindowLayout98.RequireBackground();")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    parser.add_argument("fixture", type=Path)
    parser.add_argument("--verify-driver-audio", action="store_true")
    args = parser.parse_args()
    cars = [(403171, False), (403174, True), (403174, False),
            (403171, True), (403174, True), (403171, False)]
    expected = {"expected": [{
        "kuid": "8123456:410091:4",
        "name": "Copper Loop Transfer",
        "vehicles": [{"kuid": f"8123456:{content}:2", "facing": facing} for content, facing in cars],
    }]}
    (args.fixture / "fixture.json").write_text(json.dumps(expected, indent=2), encoding="utf-8")
    args.output.write_text(generate(args.verify_driver_audio), encoding="utf-8")
