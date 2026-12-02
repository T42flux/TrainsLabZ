"""Exercise the general host importer with two independently authored Classic route pairs."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
import shutil
import subprocess
import sys
from zipfile import ZIP_DEFLATED, ZipFile

from check_classic_route_pair98 import FIRST, SECOND, PROFILE_ID, author_second, paint_folder
from check_classic_vehicle_source_cli98 import write_stored_cdp
from import_local_kuid98 import checked_key, source_folder
from prepare_authored_miniature_session98 import native_config
from stage_prepared_classic_playtest98 import sha


def key(text):
    return checked_key(*map(int, text.split(":")))


def files(root):
    return {path.relative_to(root).as_posix(): sha(path) for path in root.rglob("*") if path.is_file()}


def owner(root, source, kuid):
    target = root / source_folder(key(kuid))
    shutil.copytree(source, target)
    return target


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("assets", "retained", "output"):
        parser.add_argument(name, type=Path)
    parser.add_argument("--admitted-state", type=Path, help="An isolated completed CDP2 window state with a Driver save")
    parser.add_argument("--wet-providers", action="store_true", help="Also pass the same authored water2 owner loose and in CDP2")
    args = parser.parse_args()
    out = args.output.resolve()
    out.mkdir()
    cli = Path(__file__).with_name("import_local_kuid98.py")
    stock = args.assets.resolve()
    stock_pin = sha(stock / "manifest.json")
    route_path = args.retained / "source/maps" / FIRST["map"]
    first_route = route_path / "native-source/route"
    first_profile = route_path / "surveyor/bundles" / PROFILE_ID / "session"
    first_environment = args.retained / "world-environment.json"
    first_paint = out / "first-paint"
    paint_folder(first_paint, FIRST)
    second_route, second_profile, second_environment = (out / name for name in ("second-map", "second-profile", "second-environment.json"))
    author_second(second_route, second_profile, second_environment)
    second_paint = out / "second-paint"
    paint_folder(second_paint, SECOND)
    materials = out / "track-materials.json"
    renderer = json.loads((stock / "maps/usa-city-and-country/manifest.json").read_bytes())
    materials.write_text(json.dumps(renderer["trackMaterials"]), encoding="utf-8")
    first_sources = (first_route, first_profile, first_paint)
    second_sources = (second_route, second_profile, second_paint)
    source_pins = [files(path) for path in (*first_sources, *second_sources)]
    typed_owners = out / "source-cdp2"
    for kind, folder in zip(("route", "profile", "paint"), second_sources, strict=True):
        owner(typed_owners, folder, SECOND[kind])
    archive = out / "mill-pair.cdp2"
    write_stored_cdp(typed_owners, archive)
    archive_pin = sha(archive)

    checks = {}

    def invoke(name, environment, sources, state, *extra, expected=None):
        command = [sys.executable, "-B", cli, "--assets", stock, "--state-dir", state, *extra, *sources]
        if environment:
            command[3:3] = ["--route-environment", environment, "--route-track-materials", materials]
        run = subprocess.run(command, capture_output=True, text=True, timeout=90)
        (out / (name + ".stderr.log")).write_text(run.stderr, encoding="utf-8")
        if expected:
            assert run.returncode != 0 and expected in run.stderr, (name, run.returncode, run.stdout, run.stderr)
            checks[name] = {"refused": expected, "returnCode": run.returncode}
            return None
        assert run.returncode == 0, (name, run.stderr)
        rows = json.loads(run.stdout)["assets"]
        checks[name] = rows
        return rows

    first_state = out / "loose" / "authored-state"
    second_state = out / "cdp2" / "authored-state"
    first, = invoke("loose", first_environment, first_sources, first_state)
    second, = invoke("cdp2", second_environment, [archive], second_state)
    for row, pair, state in ((first, FIRST, first_state), (second, SECOND, second_state)):
        assert row["status"] == "queued-for-restart" and row["authoredProfile"] == pair["profile"]
        root = Path(row["path"])
        assert root.parent == state / "UserData/editing/kuid-inbox/prepared-scenes" and sha(root / "scene.json") == row["sceneSha256"]

    second_folder = Path(second["path"])
    installed_pins = files(second_folder)
    repeated, = invoke("existing-route", second_environment, second_sources, second_state)
    assert repeated["status"] == "already-queued" and repeated["sceneSha256"] == second["sceneSha256"]
    assert files(second_folder) == installed_pins and len([path for path in second_folder.parent.iterdir() if path.is_dir()]) == 1

    portable = out / "portable-mill"
    unused = out / "untouched-state"
    exported, = invoke("portable-folder", second_environment, second_sources, unused, "--package-folder", portable)
    assert exported["status"] == "prepared" and files(portable) == installed_pins and not unused.exists()

    first_zip, second_zip, repeated_zip = (out / name for name in ("miniature-import-yard.zip", "mill-cut-and-depot.zip", "mill-repeat.zip"))
    for name, environment, sources, scene, target in (
        ("loose-zip", first_environment, first_sources, first, first_zip),
        ("cdp2-zip", second_environment, [archive], second, second_zip),
        ("loose-repeat-zip", second_environment, second_sources, second, repeated_zip),
    ):
        zip_row, = invoke(name, environment, sources, unused, "--package", target)
        assert zip_row["status"] == "prepared" and zip_row["sceneSha256"] == scene["sceneSha256"]
        expected_files = files(Path(scene["path"]))
        with ZipFile(target) as packed:
            assert packed.namelist()[0] == "scene.json" and set(packed.namelist()) == set(expected_files)
            assert all(item.compress_type == ZIP_DEFLATED and sha256(packed.read(item)).hexdigest() == expected_files[item.filename]
                       for item in packed.infolist())
    portable_digest = sha(second_zip)
    assert sha(repeated_zip) == portable_digest
    invoke("zip-target-already-exists", second_environment, [archive], unused, "--package", second_zip,
           expected="Destination already exists")
    bad_extension = out / "not-a-route.tlkuid"
    invoke("zip-required-for-route-package", second_environment, [archive], unused, "--package", bad_extension,
           expected="Classic routes require a .zip destination")
    assert sha(second_zip) == portable_digest and not bad_extension.exists() and not unused.exists()

    water = out / "water-provider"
    water.mkdir()
    (water / "config.txt").write_text('kuid <kuid:973015:330207>\nkind water2\nusername "Independent water provider"\n',
                                      encoding="ascii")
    typed, = invoke("unused-water-provider-on-dry-route", second_environment, [*second_sources, water], second_state)
    assert typed["status"] == "already-queued" and typed["sceneSha256"] == second["sceneSha256"]

    mismatch = out / "wrong-revision-profile"
    shutil.copytree(second_profile, mismatch)
    wrong_key = SECOND["route"].rsplit(":", 1)[0] + ":3"
    (mismatch / "config.chump").write_bytes(native_config("profile", SECOND["profile"], "Wrong revision", "", wrong_key))
    refused = out / "refused-folder"
    invoke("mismatched-profile", second_environment, [second_route, mismatch, second_paint], second_state,
           "--package-folder", refused, expected="must link to the exact selected map revision")
    assert not refused.exists() and files(second_folder) == installed_pins

    changed = out / "changed-profile"
    shutil.copytree(second_profile, changed)
    (changed / "config.chump").write_bytes(native_config("profile", SECOND["profile"], "Different profile bytes", "", SECOND["route"]))
    invoke("same-route-different-profile", second_environment, [second_route, changed, second_paint], second_state,
           expected="A different scene for this map ID or route KUID is already in the inbox")
    assert files(second_folder) == installed_pins

    stock_route, stock_profile = out / "stock-route-claim", out / "stock-profile-claim"
    shutil.copytree(second_route, stock_route)
    shutil.copytree(second_profile, stock_profile)
    stock_key = "970000:1:0"
    (stock_route / "config.chump").write_bytes(native_config("map", stock_key, "Stock KUID claim", ""))
    (stock_profile / "config.chump").write_bytes(native_config("profile", SECOND["profile"], "Stock profile claim", "", stock_key))
    invoke("stock-route-kuid-collision", second_environment, [stock_route, stock_profile, second_paint], unused,
           expected="Route new-route is already registered")
    invoke("absent-exact-paint", second_environment, [second_route, second_profile], unused,
           expected=SECOND["paint"])
    invoke("missing-profile", second_environment, [second_route, second_paint], unused,
           expected="Found 1 map(s) and 0 profile(s)")
    malformed_environment = out / "malformed-environment.json"
    malformed_environment.write_text("[]", encoding="ascii")
    invoke("invalid-environment", malformed_environment, second_sources, unused,
           expected="The route environment must name a valid map ID")
    unrelated = out / "unrelated-scenery"
    unrelated.mkdir()
    (unrelated / "config.chump").write_bytes(native_config("scenery", "973015:330299:0", "Unrelated source", ""))
    invoke("unrelated-owner", second_environment, [*second_sources, unrelated], unused,
           expected="973015:330299:0 (scenery)")
    assert not unused.exists()

    none, = invoke("missing-route-options", None, [second_route], out / "diagnostics-only")
    assert none["status"] == "unsupported" and "matching map and profile" in none["reason"] and "--route-track-materials" in none["reason"]
    if args.admitted_state:
        admitted = args.admitted_state.resolve()
        data = admitted / "UserData"
        saved = data / "saves"
        active = data / "local/routes/prepared-runtime98/last-admitted-routes.json"
        saves_before, active_before = files(saved), active.read_bytes()
        assert saves_before and json.loads(active_before)[SECOND["map"]] == second["sceneSha256"]
        replay, = invoke("admitted-route-and-existing-save", second_environment, second_sources, admitted)
        assert replay["status"] == "already-queued" and replay["sceneSha256"] == second["sceneSha256"]
        invoke("admitted-route-conflict", second_environment, [second_route, changed, second_paint], admitted,
               expected="A different scene for this map ID or route KUID is already in the inbox")
        assert files(saved) == saves_before and active.read_bytes() == active_before
    if args.wet_providers:
        from check_classic_route_water98 import add_water
        from check_classic_route_water_source98 import CONTENT, SETTINGS, USER, folder

        wet = out / "wet-route"
        shutil.copytree(second_route, wet)
        water_key = USER, CONTENT, 2
        water_kuid = ":".join(map(str, water_key))
        _, cells = add_water(wet, water_kuid)
        water = folder(out / "authored-water2", water_key)
        wet_sources = (wet, second_profile, second_paint, water)
        wet_keys = (SECOND["route"], SECOND["profile"], SECOND["paint"], water_kuid)
        wet_owners = out / "wet-cdp2-owners"
        for source, kuid in zip(wet_sources, wet_keys, strict=True):
            owner(wet_owners, source, kuid)
        wet_archive = out / "wet-pair.cdp2"
        write_stored_cdp(wet_owners, wet_archive)
        wet_sources_before = [files(path) for path in wet_sources]
        wet_archive_hash = sha(wet_archive)
        wet_loose = out / "wet-portable-folder"
        wet_zip = out / "wet-portable-archive.zip"
        invoke("wet-loose-provider", second_environment, wet_sources, unused, "--package-folder", wet_loose)
        invoke("wet-cdp2-provider", second_environment, [wet_archive], unused, "--package", wet_zip)
        relative = "maps/" + SECOND["map"] + "/"
        water_loose = json.loads((wet_loose / relative / "water.json").read_bytes())
        with ZipFile(wet_zip) as packed:
            water_archive = json.loads(packed.read(relative + "water.json"))
            assert packed.read(relative + "water_opacity.png") == (wet_loose / relative / "water_opacity.png").read_bytes()
        for baked in (water_loose, water_archive):
            assert baked["cells"] == cells and baked["settings"] == SETTINGS and baked["asset"]["providerKuid"] == water_kuid
            assert baked["sourceSha256"] == sha(wet / "mapfile.gnd")
        assert water_loose["asset"]["sourceType"] == "folder" and water_loose["asset"]["archive"] is None
        assert water_archive["asset"]["sourceType"] == "cdp" and water_archive["asset"]["archiveSha256"] == wet_archive_hash
        assert sha(wet_archive) == wet_archive_hash and wet_sources_before == [files(path) for path in wet_sources] and not unused.exists()
    assert sha(archive) == archive_pin and source_pins == [files(path) for path in (*first_sources, *second_sources)]
    assert sha(stock / "manifest.json") == stock_pin
    result = {"passed": True, "checks": checks, "sourceCdp2Sha256": archive_pin,
              "portableZipSha256": {first_zip.name: sha(first_zip), second_zip.name: portable_digest},
              "sceneMembers": len(installed_pins), "sourcesUnchanged": True}
    (out / "result.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(result, indent=2))


if __name__ == "__main__":
    main()
