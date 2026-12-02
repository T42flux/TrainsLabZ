"""Admit a generic Classic map/profile output using the ordinary game receivers."""

import argparse
from hashlib import sha256
import json
import os
from pathlib import Path
import shutil
import subprocess

from run_prepared_scene_root_inbox98 import window_source

HERE = Path(__file__).resolve().parent


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("stage", "prepared", "state", "output"):
        parser.add_argument(name, type=Path)
    parser.add_argument("phase", choices=("admit", "edit", "resume"))
    parser.add_argument("--already-queued", action="store_true", help="Use the exact folder already queued by the normal host CLI")
    parser.add_argument("--water-proof", type=Path, help="Check the independent wet-route oracle and its GPU water batches")
    options = parser.parse_args()
    stage, prepared, state, output = [getattr(options, field).resolve()
                                      for field in ("stage", "prepared", "state", "output")]
    output.mkdir()
    package = prepared if options.already_queued else prepared / "scene"
    if options.already_queued:
        queue = state / "authored-state/UserData/editing/kuid-inbox/prepared-scenes"
        if package.parent != queue or not package.is_dir():
            raise ValueError("Use the actual prepared scene folder from the isolated CLI state")
        scene = json.loads((package / "scene.json").read_bytes())
        route = package / "maps" / scene["map"]
        native = json.loads((route / "authored/session.json").read_bytes())
        handles = json.loads((route / "link_handles.json").read_bytes())
        receipt = dict(map=scene["map"], routeKuid=scene["routeKuid"], profileKuid=native["kuid"],
                       session=native["id"], datSha256=native["sourceSha256"], sourceLinks=len(handles["links"]),
                       sceneSha256=sha256((package / "scene.json").read_bytes()).hexdigest())
    else:
        receipt = json.loads((prepared / "result.json").read_bytes())
    route = package / "maps" / receipt["map"]
    source_profile = route / "authored" / "session.json"
    profile_title = json.loads(source_profile.read_bytes())["name"]
    visible = options.phase != "admit"
    if options.phase != "resume":
        if not options.already_queued:
            state.mkdir()
            shutil.copytree(package, state / "authored-state/UserData/editing/kuid-inbox/converted-pair")
        (state / "authored-source.json").write_text(json.dumps(dict(
            datSha256=receipt["datSha256"], packaged=dict(hash=receipt["sceneSha256"]))), encoding="utf-8")

    base = window_source(output) if visible else HERE / "Build98PreparedAuthoredSessionProbe.cs"
    source = base.read_text(encoding="utf-8-sig")
    if options.water_proof:
        if not visible:
            raise ValueError("Water rendering checks require an edit or resume window")
        rows = json.loads(options.water_proof.read_bytes())["cases"]
        expected, = [row for row in rows if row.get("route") == receipt["map"] and "colour" in row]
        cells = ", ".join(f'new WaterCell({c["boardH"]}, {c["boardV"]}, {c["h"]}, {c["v"]}, {c["height"]}f)'
                          for c in expected["cells"])
        colour = ", ".join(f"{v}f" for v in expected["colour"])
        extra_material = ""
        if "opacityAmount" in expected:
            extra_material = (f'water.OpacityAmount == {expected["opacityAmount"]}f && '
                              f'water.Opacity is {{ Width: {expected["width"]}, Height: {expected["height"]} }} && ')
        marker = '            Until("Main Menu opens"'
        water_check = f'''            void CheckWater(Scene scene, string mode)
            {{
                var expected = new WaterCell[] {{ {cells} }};
                var water = scene.Assets.Water;
                Require(water != null && water.Cells.SequenceEqual(expected) &&
                    water.Color == new OpenTK.Mathematics.Vector4({colour}) &&
                    {extra_material}scene.WaterOpacity != null &&
                    scene.WaterMeshes.Count == expected.GroupBy(c => (c.BoardH, c.BoardV, c.Height)).Count(),
                    mode + " did not retain the authored cell heights, colour, opacity texture and drawing batches.");
                Pass(mode + " binds the authored water and uploads its drawing resources",
                    new {{ cells = expected.Length, batches = scene.WaterMeshes.Count }});
            }}
'''
        edits = [(marker, water_check + marker)]
        for marker, phase, scene in [
            ("                    Pass(step, new { dat, route = original.RouteId", "Surveyor", '(Scene)Get(window, "_scene")!'),
            ("                Pass(step, new { driverScene.Assets.MapId", "Driver F2", "driverScene"),
            ("                Pass(step, new { previous.Process, reader", "Cold Resume", "scene"),
        ]:
            edits.append((marker, f'                CheckWater({scene}, "{phase}");\n' + marker))
        for old, new in edits:
            if source.count(old) != 1:
                raise ValueError(f"Water test anchor changed: {old}")
            source = source.replace(old, new)
    if visible and options.already_queued:
        source = source.replace("int x = work.Left + (work.Right - work.Left - width) / 2;",
                                "int x = work.Left + 12;")
        source = source.replace('                Click("main-routes");', '''                Click("main-content");
                Until("Imported Content finishes reading the queued routes", () =>
                    Control("imported98-section-5") is not null &&
                    Get(window, "_importedInventory98") is not null && Get(window, "_importedRead98") is null);
                Click("imported98-section-5");
                Click("imported98-details-" + Route);
                Require(Get(window, "_importedSelected98") is ImportedContentRow98 row &&
                    row.Kuid == Route && row.Section == "Routes" && row.Description == "Installed prepared runtime route.",
                    "Imported Content selected a different route.");
                Pass(step, new { route = Route, package, name = ((ImportedContentRow98)Get(window, "_importedSelected98")!).Name });
                Click("placeholder93-back");
                Click("main-routes");''')
    for previous, actual in {
        "miniature-import-yard": receipt["map"], "971234:200001:0": receipt["routeKuid"],
        "971234:200002:0": receipt["profileKuid"], "971234-200002": receipt["session"],
        "Miniature Yard Inspection": profile_title,
    }.items():
        source = source.replace(json.dumps(previous), json.dumps(actual))
    if not visible:
        source = source.replace("wire.Track.RawLinks.Count == 1", f'wire.Track.RawLinks.Count == {receipt["sourceLinks"]}')
    production_probe = output / "RoutePairRuntimeProbe.cs"
    production_probe.write_text(source, encoding="utf-8")

    sdk = Path(os.environ["ProgramFiles"]) / "dotnet"
    dotnet = sdk / "dotnet.exe"
    csc = sdk / "sdk/8.0.412/Roslyn/bincore/csc.dll"
    reference = sdk / "packs/Microsoft.NETCore.App.Ref/8.0.18/ref/net8.0"
    refs = [f"-reference:{path}" for root in (reference, stage) for path in sorted(root.glob("*.dll"))]
    probe = output / "probe.dll"
    (output / "inputs.json").write_text(json.dumps(dict(
        stage=str(stage), dllSha256=sha256((stage / "TrainzLab.dll").read_bytes()).hexdigest(),
        phase=options.phase, package=receipt["sceneSha256"], profile=receipt["datSha256"],
        sourceSha256=sha256(production_probe.read_bytes()).hexdigest()), indent=2), encoding="utf-8")
    with (output / "build.log").open("wb") as log:
        subprocess.run([dotnet, csc, "-nologo", "-noconfig", "-target:exe", "-langversion:12.0", "-nullable:enable",
                        f"-out:{probe}", *refs, production_probe], check=True, timeout=45,
                       stdout=log, stderr=subprocess.STDOUT)
    env = dict(os.environ, PATH=f"{stage / 'runtimes/win-x64/native'}{os.pathsep}{os.environ['PATH']}",
               BUILD93_PAYLOAD=str(stage), B98_AUTHORED_MINIATURE_STOCK=str(stage / "TrainzResources"),
               B98_AUTHORED_MINIATURE_SOURCE=str(state), B98_AUTHORED_MINIATURE_PHASE=options.phase,
               TRAINZLAB_GAMEPLAY_BACKEND="csharp", ALSOFT_DRIVERS="null")
    with (output / "run.log").open("wb") as log:
        run = subprocess.run([dotnet, "exec", "--runtimeconfig", stage / "TrainzLab.runtimeconfig.json", "--depsfile",
                              stage / "TrainzLab.deps.json", probe, stage, output],
                             env=env, timeout=260, stdout=log, stderr=subprocess.STDOUT)
    result = output / "result.json"
    if result.is_file():
        print(result.read_text(encoding="utf-8"))
    return run.returncode


if __name__ == "__main__":
    raise SystemExit(main())
