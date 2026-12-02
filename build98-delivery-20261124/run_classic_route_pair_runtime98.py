"""Admit a generic Classic map/profile output using the ordinary game receivers."""

import argparse
from hashlib import sha256
import json
import os
from pathlib import Path
import shutil
import subprocess
from zipfile import ZipFile

from run_prepared_scene_root_inbox98 import window_source

HERE = Path(__file__).resolve().parent


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("stage", "prepared", "state", "output"):
        parser.add_argument(name, type=Path)
    parser.add_argument("phase", choices=("admit", "edit", "resume"))
    parser.add_argument("--already-queued", action="store_true", help="Use the exact folder already staged or queued by normal intake")
    parser.add_argument("--inbox-archive", type=Path, help="Drop the matching scene ZIP in the ordinary Windows inbox")
    parser.add_argument("--profile-kuid", help="Select an exact prepared sibling profile and keep its own test checkpoint proof")
    parser.add_argument("--water-proof", type=Path, help="Check the independent wet-route oracle and its GPU water batches")
    parser.add_argument("--clock-proof", type=Path, help="Check the clock set by the imported session rule in Driver")
    parser.add_argument("--train-count", type=int, help="Verify the source train count at admission, F2 and cold Resume")
    parser.add_argument("--reuse-installed", action="store_true", help="Reuse the same exact already copied private fixture")
    parser.add_argument("--stock-assets", type=Path, help="An existing staged stock assets root for an isolated private DLL")
    options = parser.parse_args()
    stage, prepared, state, output = [getattr(options, field).resolve()
                                      for field in ("stage", "prepared", "state", "output")]
    output.mkdir()
    if options.already_queued and options.inbox_archive is not None:
        raise ValueError("Choose already queued input or an inbox archive")
    direct = options.already_queued or options.inbox_archive is not None
    package = prepared if direct else prepared / "scene"
    if direct:
        queue = state / "authored-state/UserData/editing/kuid-inbox/prepared-scenes"
        selected = options.already_queued and package.parent == queue / ".queued"
        if not package.is_dir() or (options.already_queued and package.parent not in (queue, queue.parent) and not selected):
            raise ValueError("Use the actual prepared scene folder from the isolated CLI state")
        scene = json.loads((package / "scene.json").read_bytes())
        route = package / "maps" / scene["map"]
        if options.profile_kuid:
            programs = json.loads((route / "authored/programs.json").read_bytes())["sessions"]
            declaration, = [row for row in programs if row["kuid"] == options.profile_kuid]
            source_profile = package / declaration["dataPath"]
        else:
            source_profile = route / "authored/session.json"
        native = json.loads(source_profile.read_bytes())
        handles = json.loads((route / "link_handles.json").read_bytes())
        receipt = dict(map=scene["map"], routeKuid=scene["routeKuid"], profileKuid=native["kuid"],
                       session=native["id"], datSha256=native["sourceSha256"], sourceLinks=len(handles["links"]),
                       sceneSha256=sha256((package / "scene.json").read_bytes()).hexdigest())
        if selected and (package.name != receipt["sceneSha256"] or
                         (queue / ".active" / receipt["map"]).read_text(encoding="utf-8") != receipt["sceneSha256"]):
            raise ValueError("The prepared cache must have the matching explicit scene selection")
    else:
        if options.profile_kuid:
            raise ValueError("Select a queued or directly supplied prepared scene for an exact profile")
        receipt = json.loads((prepared / "result.json").read_bytes())
        route = package / "maps" / receipt["map"]
        source_profile = route / "authored" / "session.json"
    profile_title = json.loads(source_profile.read_bytes())["name"]
    source_fixture = "authored-source.json" if not options.profile_kuid else f"authored-source-{receipt['session']}.json"
    visible = options.phase != "admit"
    if options.phase != "resume":
        if options.reuse_installed:
            installed = state / "authored-state/UserData/editing/kuid-inbox/converted-pair/scene.json"
            if options.inbox_archive is not None or options.already_queued or sha256(installed.read_bytes()).hexdigest() != receipt["sceneSha256"]:
                raise ValueError("The existing private state has another scene receipt")
        elif not options.already_queued:
            state.mkdir()
            inbox = state / "authored-state/UserData/editing/kuid-inbox"
            if options.inbox_archive is None:
                shutil.copytree(package, inbox / "converted-pair")
            else:
                archive = options.inbox_archive.resolve()
                with ZipFile(archive) as source_zip:
                    if sha256(source_zip.read("scene.json")).hexdigest() != receipt["sceneSha256"]:
                        raise ValueError("The inbox ZIP has a different scene receipt")
                inbox.mkdir(parents=True)
                shutil.copyfile(archive, inbox / archive.name)
        (state / source_fixture).write_text(json.dumps(dict(
            datSha256=receipt["datSha256"], packaged=dict(hash=receipt["sceneSha256"]))), encoding="utf-8")

    base = window_source(output) if visible else HERE / "Build98PreparedAuthoredSessionProbe.cs"
    source = base.read_text(encoding="utf-8-sig")
    if options.profile_kuid:
        source = source.replace('"authored-source.json"', json.dumps(source_fixture))
        source = source.replace('"authored-driver-evidence.json"', json.dumps(f"authored-driver-evidence-{receipt['session']}.json"))
        if visible:
            source = source.replace('"Yard Inspection at 15:00"', json.dumps(profile_title + " edited"))
            original = '                Click("saved-row-0");'
            if source.count(original) != 1:
                raise ValueError("Saved session row selection anchor changed")
            source = source.replace(original, '''                var saves = ((IEnumerable)Get(window, "_browserSaves")!).Cast<object>().ToArray();
                int selected = Array.FindIndex(saves, row => Equals(Get(row, "Path"), previous.Path));
                Require(selected >= 0, "The selected profile checkpoint was not listed alongside its sibling.");
                Click("saved-row-" + selected);''')
    if visible:
        resolve = "            assets = PreparedRuntimeScenes98.Resolve(stock, state);"
        if source.count(resolve) != 1:
            raise ValueError("Prepared scene resolver anchor changed")
        source = source.replace(resolve, resolve + '''
            if (assets == stock)
                foreach (var entry in DebugLog.Snapshot().Where(row => row.Source == "prepared-runtime-scene"))
                    Console.Error.WriteLine(entry.Message);''')
    if options.train_count is not None and options.train_count < 0:
        raise ValueError("The expected source train count must be nonnegative")
    if visible and options.train_count is not None:
        count_check = "world.Trains.Count == (powered ? 1 : 0)"
        cold_pass = "                Pass(step, new { previous.Process, reader"
        if source.count(count_check) != 1 or source.count(cold_pass) != 1:
            raise ValueError("Authored population check anchor changed")
        source = source.replace(count_check, f"world.Trains.Count == {options.train_count}")
        source = source.replace(cold_pass, f'''                Require(((TrainSim)Get(window, "_sim")!).Trains.Count == {options.train_count},
                    "Cold Resume published a different number of authored trains.");
''' + cold_pass)
    if options.clock_proof:
        oracle = json.loads(options.clock_proof.read_bytes())
        if not visible or oracle["scene"] != receipt["sceneSha256"] or oracle["profileDat"] != receipt["datSha256"]:
            raise ValueError("Clock check requires a matching authored package and visible Driver phase")
        target = int(oracle["hour"]) * 60 + int(oracle["minute"])
        marker = '            Until("Main Menu opens"'
        method = f'''            void CheckImportedClock(string mode)
            {{
                var environment = Get(window, "_environment")!;
                double Hours() => (double)Get(environment, "TimeOfDayHours")!;
                Until(mode + " applies the imported clock rule", () =>
                    Math.Floor(Hours() * 60 + .001) == {target});
                Pass(mode + " runs the matching imported time rule", new {{ hour = Hours(), rule = ClockRule() }});
            }}
'''
        for old, replacement in [
            (marker, method + marker),
            ("                Pass(step, new { driverScene.Assets.MapId", '                CheckImportedClock("F2");\n'),
            ("                Pass(step, new { previous.Process, reader", '                CheckImportedClock("Resume");\n'),
        ]:
            if source.count(old) != 1:
                raise ValueError("Authored rule check anchor changed")
            source = source.replace(old, replacement if old == marker else replacement + old)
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
    if visible and direct:
        slot = os.environ.get("B98_FUNCTIONAL_WINDOW_SLOT", "left")
        if slot not in ("left", "center", "right"):
            raise ValueError(f"Invalid functional window slot: {slot}")
        if slot != "center":
            x = "work.Left + 12" if slot == "left" else "work.Right - width - 12"
            source = source.replace("int x = work.Left + (work.Right - work.Left - width) / 2;", f"int x = {x};")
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
        if options.train_count is not None:
            marker = "selected.Consists.Count == (powered ? 1 : 0)"
            if source.count(marker) != 1:
                raise ValueError("Authored population admission check anchor changed")
            source = source.replace(marker, f"selected.Consists.Count == {options.train_count}")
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
        inboxArchiveSha256=sha256(options.inbox_archive.read_bytes()).hexdigest() if options.inbox_archive else None,
        sourceSha256=sha256(production_probe.read_bytes()).hexdigest()), indent=2), encoding="utf-8")
    with (output / "build.log").open("wb") as log:
        subprocess.run([dotnet, csc, "-nologo", "-noconfig", "-target:exe", "-langversion:12.0", "-nullable:enable",
                        f"-out:{probe}", *refs, production_probe], check=True, timeout=45,
                       stdout=log, stderr=subprocess.STDOUT)
    env = dict(os.environ, PATH=f"{stage / 'runtimes/win-x64/native'}{os.pathsep}{os.environ['PATH']}",
               BUILD93_PAYLOAD=str(stage), B98_AUTHORED_MINIATURE_STOCK=str((options.stock_assets or stage / "TrainzResources").resolve()),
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
