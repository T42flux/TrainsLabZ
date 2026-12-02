"""Follow authored native bridge lanes through the ordinary Edit Session, Save and F2."""
import argparse
import json
import os
import sys
from pathlib import Path

import run_classic_route_pair_runtime98 as route_runner


def instrument(source, proof):
    def replace(old, new):
        nonlocal source
        if source.count(old) != 1:
            raise ValueError(f"Bridge runtime probe anchor changed: {old}")
        source = source.replace(old, new)

    replace("using TrainzLab.Assets;",
            "using OpenTK.Mathematics;\nusing TrainzLab.Assets;\nusing TrainzLab.Engine.Surveyor.Backend20;")
    replace("int x = work.Left + (work.Right - work.Left - width) / 2;",
            'int x = Environment.GetEnvironmentVariable("B98_FUNCTIONAL_WINDOW_SLOT") == "left"'
            " ? work.Left + 12 : work.Right - width - 12;")
    evidence = json.dumps(json.dumps(proof, separators=(",", ":")))
    surveyor = '''                    var bridgeSurveyor = (SurveyorSourcePacket20)Get(editor, "CurrentSource20")!;
                    int surveyorIndices = bridgeSurveyor.Meshes.Where(mesh => mesh.Handle == BridgeParent)
                        .Sum(mesh => Convert.ToInt32(Get(mesh, "IndexCount97f11")));
                    Require(surveyorIndices > 0, "Surveyor emitted no deck triangles for the exact owner.");
                    CheckBridge((Scene)Get(window, "_scene")!, bridgeSurveyor.Source!, bridgeSurveyor.Bounds[BridgeParent],
                        surveyorIndices, "Surveyor");
                    foreach (uint handle in bridgeSurveyor.Links[BridgeParent].Children.Select(lane => lane.Link).Append(BridgeParent))
                        bridgeCurves.Add(handle, (bridgeSurveyor.CurveWords[handle], bridgeSurveyor.Bounds[handle]));
'''
    driver = '''                var bridgeDriver = world.AuthoredGeometry!.Route;
                Require(ReferenceEquals(bridgeDriver.Source, driverScene.Assets.AuthoredRoute), "Driver uses different draw and live track banks.");
                CheckBridge(driverScene, bridgeDriver.Source, bridgeDriver.Catalog.Build(BridgeParent).Bounds, 0, "Driver F2");
                foreach (var (handle, before) in bridgeCurves)
                {
                    var after = bridgeDriver.Catalog.Build(handle);
                    uint[] words = new[] { after.Sector, BitConverter.SingleToUInt32Bits(after.TraversalLength) }
                        .Concat(after.Curve!.Coefficients.Select(BitConverter.SingleToUInt32Bits)).ToArray();
                    Require(before.words.SequenceEqual(words) && before.bounds == after.Bounds,
                        "F2 changed the native coefficients or bounds for bridge or lane " + handle);
                }
                Pass("F2 retains exact curve words and native bounds",
                    bridgeCurves.ToDictionary(x => x.Key, x => new { x.Value.words, x.Value.bounds }));
'''
    for marker, check in [
        ("                    Pass(step, new { dat, route = original.RouteId", surveyor),
        ("                Pass(step, new { driverScene.Assets.MapId", driver),
    ]:
        replace(marker, check + marker)
    methods = '''
            var bridgeCurves = new Dictionary<uint, (uint[] words, NativeCellBounds bounds)>();
            const uint BridgeParent = BRIDGE_PARENTu;
            using var authoredBridge = JsonDocument.Parse(BRIDGE_EVIDENCE);
            void CheckBridge(Scene scene, AuthoredRouteData source, NativeCellBounds bounds, int deckIndices, string mode)
            {
                var expected = authoredBridge.RootElement;
                Require(source.Sha256 == expected.GetProperty("authoredTrack").GetString(), "Bridge scene consumed a different source track bank.");
                var deck = source.Links[BridgeParent];
                string model = deck.Kuid;
                float height = expected.GetProperty("height").GetSingle();
                Require(deck.Kind == "rBkt" && scene.Assets.SplineAssets[model].Class == "bridge" &&
                    KeyMatches(model, "kuid") &&
                    scene.Assets.SourceBridgeSpecifications?.Specifications[model].Height == height,
                    "The source deck did not select the exact bridge asset and authored height.");
                bool KeyMatches(string wire, string field) => wire == expected.GetProperty(field).GetString();
                Vector3 At(uint knot)
                {
                    var point = source.Knots[knot].Point;
                    Require(point.Sector == 0, "Authored test bridge moved away from its source sector.");
                    return point.Position;
                }
                Vector3 Site(string key)
                {
                    var xyz = expected.GetProperty(key).EnumerateArray().Select(field => field.GetSingle()).ToArray();
                    return new(xyz[0], xyz[1], xyz[2]);
                }
                Vector3 begin = At(deck.Start), end = At(deck.End);
                Require(begin == Site("start") && end == Site("stop"), "Bridge endpoints lost their exact authored positions.");
                var tangent = Vector2.Normalize(end.Xy - begin.Xy);
                var normal = new Vector2(-tangent.Y, tangent.X);
                var expectedLanes = expected.GetProperty("lanes").EnumerateArray().ToArray();
                Require(deck.Children.Count == expectedLanes.Length, "Bridge lane count differs from its authored child table.");
                var lanes = deck.Children.Select((lane, i) =>
                {
                    var author = expectedLanes[i];
                    var track = source.Links[lane.Link];
                    bool reversed = author.GetProperty("reversed").GetBoolean();
                    float offset = author.GetProperty("offset").GetSingle();
                    float near = Vector2.Dot(At(lane.Start).Xy - begin.Xy, normal);
                    float far = Vector2.Dot(At(lane.End).Xy - end.Xy, normal);
                    Require(lane.Link == author.GetProperty("handle").GetUInt32() &&
                        lane.Start == author.GetProperty("start").GetUInt32() &&
                        lane.End == author.GetProperty("end").GetUInt32() &&
                        track.Start == (reversed ? lane.End : lane.Start) &&
                        track.End == (reversed ? lane.Start : lane.End) &&
                        track.Kind == "tSkt" && KeyMatches(track.Kuid, "carried") &&
                        source.CompositeParents[lane.Link] == deck.Id &&
                        MathF.Abs(near - offset) < .001f && MathF.Abs(far - offset) < .001f,
                        $"Lane {i} changed its source type, direction, parent, or offset.");
                    return new { lane.Link, lane.Start, lane.End, reversed, near, far };
                }).ToArray();
                int cells = expected.GetProperty("waterCells").GetInt32();
                Require((scene.Assets.Water?.Cells.Length ?? 0) == cells && (scene.WaterMeshes.Count > 0) == (cells > 0),
                    "The bridge load changed its wet or dry authored ground.");
                string? roadStyle = expected.GetProperty("roadStyle").GetString();
                int roadEdges = scene.Assets.Roads?.EdgeCount ?? 0;
                Require(roadStyle is null
                    ? scene.Assets.Roads is null
                    : roadEdges > 0 && scene.Assets.RoadStyles.Any(style => style.Kuid == roadStyle),
                    "The installed road style or its independently authored path differs.");
                var center = (begin + end) * .5f;
                var across = new Vector3(normal.X, 0, -normal.Y);
                var target = new Vector3(center.X, center.Z, -center.Y);
                var along = new Vector3(tangent.X, 0, -tangent.Y);
                var offset = across * 57 + along * 16 + new Vector3(0, 37, 0);
                Call(window, "TeleportCamera", target, offset);
                for (int frame = 0; frame < 12; frame++) Pump();
                string picture = Path.Combine(output, mode.Replace(' ', '-') + "-bridge-inspection.png");
                Screenshot(window, picture);
                int drawIndices = 0;
                if (mode == "Driver F2")
                {
                    var modelMeshes = scene.Assets.SplineAssets[model].Meshes;
                    var materials = modelMeshes.Select(piece => scene.Materials[scene.Assets.Meshes[piece.MeshId].MaterialId]).ToHashSet();
                    drawIndices = scene.SplineStructureMeshes.Where(part => materials.Contains(part.Material))
                        .Sum(part => part.Mesh.IndexCount);
                    Pass("Driver bridge renderer attempted the exact deck", new { scene.BridgeCount,
                        scene.SplineStats.BridgeSpans, scene.SplineStats.BridgeModules, drawIndices,
                        totalStructureChunks = scene.SplineStructureMeshes.Count,
                        spanLog = scene.SplineStats.SpanLog, notes = scene.SplineStats.Notes });
                    Require(drawIndices > 0 && scene.SplineStats.SpanLog.Any(row => row.StartsWith("span " + model + " ")),
                        "Driver did not render the exact bridge deck in the framed area.");
                }
                Pass(mode + " emits the exact deck and carried lanes over the authored ground",
                    new { model, height, deckIndices, drawIndices, cells, waterDrawBatches = scene.WaterMeshes.Count,
                          lanes, endpoints = new[] { Site("start").ToString(), Site("stop").ToString() },
                          bounds, roadEdges, frameSha256 = Hash(picture) });
            }
'''
    methods = methods.replace("BRIDGE_PARENT", str(proof["parent"])).replace("BRIDGE_EVIDENCE", evidence)
    replace('            if (phase == "remove")', methods + '            if (phase == "remove")')
    return source


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("stage", "prepared", "state", "output"):
        parser.add_argument(name, type=Path)
    parser.add_argument("--proof", required=True, type=Path)
    parser.add_argument("--slot", required=True, choices=("left", "right"))
    parser.add_argument("--already-queued", action="store_true", help="Use the exact scene folder in the isolated prepared-scenes queue")
    args = parser.parse_args()
    receipt = args.prepared / ("scene.json" if args.already_queued else "result.json")
    map_id = json.loads(receipt.read_bytes())["map"]
    proof, = [row for row in json.loads(args.proof.read_bytes())["authored"] if row["map"] == map_id]
    window_source = route_runner.window_source

    def bridge_source(output):
        base = window_source(output)
        bridge = output / "BridgeRoutePairWindowProbe.cs"
        bridge.write_text(instrument(base.read_text(encoding="utf-8-sig"), proof), encoding="utf-8")
        return bridge

    route_runner.window_source = bridge_source
    os.environ["B98_FUNCTIONAL_WINDOW_SLOT"] = args.slot
    sys.argv = [sys.argv[0], *(str(getattr(args, name)) for name in ("stage", "prepared", "state", "output")), "edit"]
    if args.already_queued:
        sys.argv.append("--already-queued")
    return route_runner.main()


if __name__ == "__main__":
    raise SystemExit(main())
