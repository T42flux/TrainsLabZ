"""Add matched turntable views to the retained Highland Free Drive window probe."""

import argparse
from pathlib import Path

from prepare_r710_classic_drive_checks98 import highland, replace


CAPTURE = '''                if (phase == "turntables")
                {
                    Require(scene.Turntables.Tables.Count == 2, "Expected two decoded Highland turntables.");
                    int dialogs = 0;
                    while (dialogs++ < 2 && Control("quick-tip-accept") is { } hint && Get(hint, "Enabled") is true)
                        Click("quick-tip-accept");
                    if (Control("quick-ok") is { } close && Get(close, "Enabled") is true)
                        Click("quick-ok");
                    if (Control("quick-tip-accept") is { } closed && Get(closed, "Enabled") is true)
                        Click("quick-tip-accept");
                    var camera = (Camera)Get(window, "_camera")!;

                    void Capture(TurntableNetwork.Table table, string label)
                    {
                        Vector3 pivot = table.Record.Pivot;
                        float span = MathF.Max(30f, table.Record.DeckLengthM);
                        var eye = pivot + new Vector3(0.76f * span, 0.74f * span, -1.05f * span);
                        camera.Position = eye;
                        camera.LookAt(pivot);
                        camera.Zoom = 1f;
                        camera.FovDegrees = 53f;
                        Call(window, "OnRenderFrame", frame);
                        string file = Path.Combine(output, label + ".png");
                        GL.ReadBuffer(ReadBufferMode.Front);
                        try { Call(window, "SaveScreenshot", file); }
                        finally { GL.ReadBuffer(ReadBufferMode.Back); }
                        Require(File.Exists(file) && GL.GetError() == OpenTK.Graphics.OpenGL4.ErrorCode.NoError,
                            "Turntable frame was not captured cleanly.");
                        var nearby = scene.Assets.Placements.Select((p, index) => (p, index))
                            .Where(row => (row.p.Position - pivot).Length <= span * 0.85f)
                            .Select(row => new { row.index, row.p.MeshId, row.p.Name, row.p.YawDeg,
                                position = new[] { row.p.Position.X, row.p.Position.Y, row.p.Position.Z } }).ToArray();
                        Pass(label, new { file, table.Record.Kuid, table.Record.RecordOffset, table.Record.DeckHandle,
                            pivot = new[] { pivot.X, pivot.Y, pivot.Z }, eye = new[] { eye.X, eye.Y, eye.Z },
                            table.Record.RingRadiusM, table.Record.DeckLengthM, table.DeltaDeg, nearby });
                    }

                    foreach (var table in scene.Turntables.Tables)
                        Capture(table, "driver-" + table.Record.Kuid.Split(':')[1] + "-initial");
                    var rotating = scene.Turntables.Tables.Single(table => table.Record.Kuid.Split(':')[1] == "100568");
                    float initial = rotating.DeltaDeg;
                    if (scene.Turntables.CanMoveToNextStop(rotating))
                        scene.Turntables.MoveToNextStop(rotating, world.Trains);
                    else
                        scene.Turntables.MoveToPrevStop(rotating, world.Trains);
                    for (int stepIndex = 0; stepIndex < 1800 && MathF.Abs(initial - rotating.DeltaDeg) < 7f; stepIndex++)
                    {
                        if (!scene.Turntables.IsMoving(rotating)) break;
                        scene.UpdateTurntables(1f / 30f);
                    }
                    Require(MathF.Abs(initial - rotating.DeltaDeg) >= 5f, "The normal turntable move did not rotate the deck.");
                    Capture(rotating, "driver-100568-rotated");
                }
                else
                {
'''


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    source = highland()
    anchor = '                Until("Quick Drive shows the empty-world placement guide", () => Control("quick-tip-accept") is not null);'
    source = replace(source, anchor, CAPTURE + anchor)
    end = '            }\n        }\n        catch (Exception failure)'
    source = replace(source, end, '                }\n' + end)
    args.output.write_text(source, encoding="utf-8")


if __name__ == "__main__":
    main()
