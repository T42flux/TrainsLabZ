"""Exercise the normal Driver camera menu and U owner on the saved Classic route fixture."""
import argparse
from pathlib import Path

from prepare_r710_classic_drive_checks98 import highland, replace


CHECK = '''
                void PickCamera(string mode, int row)
                {
                    Click("hud-camera");
                    string id = "hud-view-" + row;
                    Until("Camera menu shows " + mode, () => Control(id) is not null);
                    Click(id);
                    Until("Driver reaches " + mode, () => Equals(Get(window, "_driverCameraMode"), mode));
                }

                step = "Turntable selection from the ordinary Driver camera menu";
                var captures = new List<object>();
                bool valid = true;
                foreach (var mode in new[] { (Name: "Chase view", Row: 1), (Name: "Map view", Row: 4) })
                {
                    PickCamera(mode.Name, mode.Row);
                    int index = (int)Get(window, "_turntableIndex")!;
                    bool mapBefore = Get(window, "DriverMapVisible") is true;
                    bool fullBefore = Get(window, "_continuousMap93") is { } map && Get(map, "FullMap") is true;
                    bool accepted = Call(window, "TrySelectTurntablePresentation") is true;
                    for (int i = 0; i < 12; i++) Pump();
                    int selected = (int)Get(window, "_turntableIndex")!;
                    var pivot = scene.Turntables.Tables[selected].Record.Pivot;
                    var delta = ((Camera)Get(window, "_camera")!).Position - pivot;
                    bool mapAfter = Get(window, "DriverMapVisible") is true;
                    bool planarAfter = Get(window, "ContinuousMapUsesPlanarInput93") is true;
                    bool mapControl = Control("map-options") is not null;
                    bool overlay = Get(window, "TurntablePresentationVisible") is true;
                    string resultingMode = (string)Get(window, "_driverCameraMode")!;
                    bool ok = accepted && selected == (index + 1) % scene.Turntables.Tables.Count &&
                        mapBefore == (mode.Row == 4) && !mapAfter && !planarAfter && !mapControl && overlay &&
                        resultingMode == "Free roaming view" && delta.Y > 30f && delta.Xz.Length < 12f;
                    valid &= ok;
                    captures.Add(new { input = mode.Name, accepted, index, selected, mapBefore, fullBefore,
                        mapAfter, planarAfter, mapControl, overlay, resultingMode, height = delta.Y, horizontal = delta.Xz.Length, ok });
                }
                File.WriteAllText(Path.Combine(output, "turntable-map-exit.json"), JsonSerializer.Serialize(new
                { passed = valid, assembly, captures }, new JsonSerializerOptions { WriteIndented = true }));
                Require(valid, "The U owner must publish the 3D turntable after Driver Map and Chase selection.");
                Pass(step, new { startingModes = 2 });
'''

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("output", type=Path)
args = parser.parse_args()
source = highland()
right = '        if (Environment.GetEnvironmentVariable("B98_FUNCTIONAL_WINDOW_SLOT") == "right") left += half;'
source = replace(source, right, right + '\n        if (Environment.GetEnvironmentVariable("B98_FUNCTIONAL_WINDOW_SLOT") == "center") left += half / 2;')
anchor = "                if (definition is null) Drive(placed);"
source = replace(source, anchor, anchor + "\n" + CHECK)
with args.output.open("x", encoding="utf-8") as stream:
    stream.write(source)
