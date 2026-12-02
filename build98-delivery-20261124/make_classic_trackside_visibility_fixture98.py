"""Build paired authored visibility boards and a malformed mixed package."""

import argparse
from pathlib import Path
import shutil

from make_classic_raw_trackside_fixture98 import (
    USER, REVISION, SPEED, SPEED_WORD, archive, envelope, native_key, native_text, number, source_folder,
)
from passive_track_objects_window98 import replace


CONTROL = 197174
CONTROL_SPEED_WORD = 0x40E00001


def write_cases(base, output):
    hidden_folder = source_folder((USER, SPEED, REVISION))
    control_folder = source_folder((USER, CONTROL, REVISION))
    true_flag = number("surveyor-only", 1, 1)
    for name in ("paired", "malformed"):
        tree = output / name
        shutil.copytree(base / "surveyor-only", tree)
        hidden = tree / hidden_folder
        control = tree / control_folder
        shutil.copytree(hidden, control)
        config = hidden / "config.chump"
        fields = config.read_bytes()[16:]
        assert fields.count(true_flag) == 1
        visible = fields.replace(native_key("kuid", SPEED), native_key("kuid", CONTROL))
        visible = visible.replace(native_text("username", "Authored Crossing Board"),
                                  native_text("username", "Authored Always Visible Board"))
        visible = visible.replace(number("speedlimit", SPEED_WORD), number("speedlimit", CONTROL_SPEED_WORD))
        (control / "config.chump").write_bytes(envelope(visible.replace(true_flag, number("surveyor-only", 0, 1))))
        if name == "malformed":
            config.write_bytes(envelope(fields.replace(true_flag, number("surveyor-only", 2, 1))))
        (output / (name + ".cdp2")).write_bytes(archive(tree, 2))


def write_window(base, output):
    source = (base / "window.generated.cs").read_text(encoding="utf-8")
    source = replace(source, '"8123456:197173:2" };', '"8123456:197173:2", "8123456:197174:2" };')
    source = replace(source, 'Windows startup publishes all three exact raw Track Objects',
                     'Windows startup publishes all four exact raw Track Objects')
    source = replace(source, '''                               new SurveyorNativeKuid(197173, (2u << 25) | 8123456u) };''',
                     '''                               new SurveyorNativeKuid(197173, (2u << 25) | 8123456u),
                               new SurveyorNativeKuid(197174, (2u << 25) | 8123456u) };''')
    source = replace(source, '"Test Offset Two-lamp Signal"];',
                     '"Test Offset Two-lamp Signal", "Authored Always Visible Board"];')
    source = replace(source, 'uint[] offsets = [0xbf880001u, 0x3ed00001u, 0x3fb00003u];',
                     'uint[] offsets = [0xbf880001u, 0x3ed00001u, 0x3fb00003u, 0x3ed00001u];')
    source = replace(source, '(.25f + .23f * i)', '(.2f + .2f * i)')
    source = replace(source, '''            string publication = Call(window, "SaveSurveyorCopy98")''',
'''            var boards = placed.Where(item => item.Key.Content is 197172 or 197174).ToArray();
            bool EditorInstances() => ((IDictionary)Get(Get(Get(window, "_surveyorEditor90")!, "_scene")!,
                "_tracksideSlots98")!) is { } current && boards.All(item => current.Contains(item.Actor));
            check("Surveyor publishes both authored boards to its real geometry batches", EditorInstances(),
                boards.Select(item => item.Actor.Id).ToArray());
            string publication = Call(window, "SaveSurveyorCopy98")''')
    source = replace(source, '''            Call(window, "StartDriverFromSurveyor96");''',
'''            Call(window, "ReopenSurveyorBundle90", publication);
            Until(() => State() == "Surveyor" && !ReferenceEquals(Get(window, "_surveyorEditor90"), tracksideEditor));
            Pump(4);
            check("Reopening the saved Surveyor scene publishes both attached boards again", EditorInstances(),
                boards.Select(item => item.Actor.Id).ToArray());
            Call(window, "StartDriverFromSurveyor96");''')
    source = replace(source, '''                bool drawn = projection.Actors.TryGetValue(member, out var projected) &&''',
                     '''                bool retained = projection.Actors.TryGetValue(member, out var projected) &&''')
    source = replace(source, '''                check("Driver reload keeps the exact attached actor and draws its own geometry", framePreserved && drawn,
                    new { item.Actor.Id, Key = item.Key.ToString(), FramePreserved = framePreserved, Drawn = drawn,''',
'''                var placement = tracksideDriver.Assets.Placements[projected!.PlacementIndices.Single()];
                string mesh = tracksideDriver.Assets.Meshes[placement.MeshId].Name;
                bool drawn = tracksideDriver.SceneryBatches.Concat(tracksideDriver.NightSceneryBatches)
                    .Any(batch => batch.MeshName == mesh);
                bool hiddenInDriver = item.Key.Content == 197172;
                check("Driver keeps the exact actor and submits geometry only when visible in this mode",
                    framePreserved && retained && drawn != hiddenInDriver &&
                    Equals(Get(placement, "SurveyorOnly98"), hiddenInDriver),
                    new { item.Actor.Id, Key = item.Key.ToString(), FramePreserved = framePreserved, Drawn = drawn,''')
    source = replace(source, '''                if (item.Key.Content == 197172)
                {
                    var nativeSession = (NativeNormalSession)Get(window, "_nativeSession")!;
                    string missingSpeedAlias = $"speedboard:native:route:{item.Actor.Id}";
                    bool absent = !nativeSession.SpeedboardLimits.ContainsKey(missingSpeedAlias) &&
                        NativeSpeedboards.Load(tracksideDriver.Assets).All(row => row.Id != missingSpeedAlias);
                    check("Legacy no-limit board stays an attached drawable and carries no Driver restriction",
                        absent && framePreserved && drawn, new { item.Actor.Id, absent, item.Position });
                }''',
'''                if (item.Key.Content is 197172 or 197174)
                {
                    var nativeSession = (NativeNormalSession)Get(window, "_nativeSession")!;
                    string aliasForBoard = $"speedboard:native:route:{item.Actor.Id}";
                    uint expected = hiddenInDriver ? 0x40f00003u : 0x40e00001u;
                    var owner = NativeSpeedboards.Load(tracksideDriver.Assets).Single(row => row.Id == aliasForBoard);
                    bool hasLimit = nativeSession.SpeedboardLimits.TryGetValue(aliasForBoard, out float limit);
                    check("Driver applies the exact attached speed restriction independently of visibility",
                        hasLimit && BitConverter.SingleToUInt32Bits(limit) == expected &&
                        owner.SpeedMps is { } registered && BitConverter.SingleToUInt32Bits(registered) == expected,
                        new { item.Actor.Id, words = BitConverter.SingleToUInt32Bits(limit).ToString("x8"), hiddenInDriver });
                }''')
    (output / "window.generated.cs").write_text(source, encoding="utf-8")


def write_registered_window(output):
    source = (output / "window.generated.cs").read_text(encoding="utf-8")
    source = replace(source, '''                bool drawn = tracksideDriver.SceneryBatches.Concat(tracksideDriver.NightSceneryBatches)
                    .Any(batch => batch.MeshName == mesh);''',
'''                var nativeBatches = tracksideDriver.SceneryBatches.Concat(tracksideDriver.NightSceneryBatches)
                    .Where(batch => batch.MeshName == mesh).ToArray();
                var batch = nativeBatches.Single();
                bool drawn = Enumerable.Range(0, batch.Count).Any(slot => batch.HiddenSlots89?[slot] != true);''')
    source = replace(source, '''                    var nativeSession = (NativeNormalSession)Get(window, "_nativeSession")!;
                    string aliasForBoard''',
'''                    var renderer = (Renderer)Get(window, "_renderer")!;
                    var position = placement.Position;
                    var eye = position + new Vector3(5, 4, 8);
                    var view = Matrix4.LookAt(eye, position + Vector3.UnitY, Vector3.UnitY);
                    var frustum = Frustum.FromViewProj(view * Matrix4.CreatePerspectiveFieldOfView(0.8f, 1f, 0.1f, 300f));
                    var savedEye = (Vector3)Get(renderer, "_eye927")!;
                    var savedCells = Get(renderer, "_cells927");
                    int before = renderer.InstancesDrawn;
                    GL.GetInteger(GetPName.CurrentProgram, out int previousProgram);
                    try
                    {
                        Set(renderer, "_eye927", eye);
                        Set(renderer, "_cells927", null!);
                        Call(Get(renderer, "_shader")!, "Use");
                        Call(renderer, "DrawBatches", new List<SceneryBatch> { batch }, frustum, false,
                            batch.Material.Blend, false, tracksideDriver.SurveyorScenery);
                    }
                    finally
                    {
                        GL.UseProgram(previousProgram);
                        Set(renderer, "_cells927", savedCells!);
                        Set(renderer, "_eye927", savedEye);
                    }
                    int submitted = renderer.InstancesDrawn - before;
                    check("Driver color renderer submits zero hidden and one visible attached instances",
                        submitted == (hiddenInDriver ? 0 : 1), new { item.Actor.Id, hiddenInDriver, submitted });
                    var nativeSession = (NativeNormalSession)Get(window, "_nativeSession")!;
                    string aliasForBoard''')
    (output / "window-registered.generated.cs").write_text(source, encoding="utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("base", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--registered-only", action="store_true")
    args = parser.parse_args()
    if not args.registered_only:
        args.output.mkdir()
        write_cases(args.base, args.output)
        write_window(args.base, args.output)
    write_registered_window(args.output)
