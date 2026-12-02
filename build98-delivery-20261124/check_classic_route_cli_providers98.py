"""Test an authored Classic train roster and rule through the general route CLI."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
import shutil
import subprocess
import sys
from zipfile import ZipFile

from check_classic_profile_rule_binding98 import with_clock


def digest(data):
    return sha256(data).hexdigest()


def inventory(paths):
    by_path = {}
    for path in paths:
        for file in sorted(path.rglob("*")) if path.is_dir() else [path]:
            if file.is_file():
                by_path[str(file)] = digest(file.read_bytes())
    return by_path


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--route-fixture", required=True, type=Path)
    parser.add_argument("--vehicle-fixture", required=True, type=Path)
    parser.add_argument("--rule-proof", required=True, type=Path)
    parser.add_argument("--malformed-profile", required=True, type=Path)
    parser.add_argument("--assets", required=True, type=Path)
    parser.add_argument("--out", required=True, type=Path)
    args = parser.parse_args()
    route = args.route_fixture.resolve()
    train = args.vehicle_fixture.resolve()
    out = args.out.resolve()
    out.mkdir()
    fixture_profile = train / "new-profile"
    refs = json.loads(args.rule_proof.read_bytes())
    profiles = {}
    for name, source, key in (
        ("authored", fixture_profile, "-3:10113:0"),
        ("wrong-rule", fixture_profile, "-3:10113:87"),
        ("wrong-train", train / "new-profile-wrong-revision", "-3:10113:0"),
        ("truncated-trailer", args.malformed_profile.resolve(), "-3:10113:0"),
    ):
        profiles[name] = profile = out / name
        shutil.copytree(source, profile)
        bank = profile / "profile.dat"
        bank.write_bytes(with_clock(bank.read_bytes(), key))

    map_source = route / "second-map"
    env = route / "second-environment.json"
    materials = route / "track-materials.json"
    paint = route / "second-paint"
    wagon = train / "wagon.tlkuid"
    duplicate = train / "wagon-duplicate.tlkuid"
    tampered = train / "tampered.tlkuid"
    inputs = (map_source, env, materials, paint, wagon, duplicate, tampered, *profiles.values())
    before = inventory(inputs)
    commands = {}

    def run(name, profile, packages=(), reason=None, route_options=True):
        destination = out / f"{name}.zip"
        state = out / f"state-{name}"
        cli = Path(__file__).with_name("import_local_kuid98.py")
        command = [sys.executable, "-B", str(cli), "--assets", str(args.assets.resolve()),
                   "--state-dir", str(state), "--package", str(destination)]
        if route_options:
            command += ["--route-environment", str(env), "--route-track-materials", str(materials)]
        for vehicle in packages:
            command += ["--vehicle-package", str(vehicle)]
        command += list(map(str, (map_source, profile, paint)))
        result = subprocess.run(command, check=False, capture_output=True, timeout=120)
        (out / f"{name}.stderr.log").write_bytes(result.stderr)
        commands[name] = dict(exitCode=result.returncode, command=command)
        if reason is None:
            assert result.returncode == 0 and destination.is_file(), result.stderr
            commands[name]["route"], = json.loads(result.stdout)["assets"]
            return destination
        assert result.returncode != 0 and reason.encode() in result.stderr, result.stderr
        assert not destination.exists() and not state.exists()
        commands[name]["refused"] = reason
        return None

    primary = run("populated", profiles["authored"], (wagon,))
    replay = run("repeat", profiles["authored"], (duplicate, wagon))
    run("missing-train", profiles["authored"], reason="8123456:196461:2")
    run("wrong-revision-train", profiles["wrong-train"], (wagon,), reason="8123456:196461:3")
    run("wrong-revision-rule", profiles["wrong-rule"], (wagon,), reason="-3:10113:87")
    run("truncated-trailer", profiles["truncated-trailer"], (wagon,), reason="Truncated TrainControls9 trailer for train 340")
    run("changed-train-package", profiles["authored"], (tampered,), reason="member differs from its digest")
    run("outside-route", profiles["authored"], (wagon,), reason="--vehicle-package requires a Classic route import",
        route_options=False)
    raw_archive = primary.read_bytes()
    assert replay.read_bytes() == raw_archive
    companion_sha = digest(wagon.read_bytes())
    dat = (profiles["authored"] / "profile.dat").read_bytes()
    with ZipFile(primary) as archive:
        scene_bytes = archive.read("scene.json")
        scene = json.loads(scene_bytes)
        files = scene["files"]
        assert sorted(archive.namelist()) == sorted({"scene.json", *files})
        assert all(digest(archive.read(name)) == sha for name, sha in files.items())
        root = f"maps/{scene['map']}"
        companions = [name for name in files if name.endswith(".tlkuid")]
        assert companions == [f"{root}/companion-packages/{companion_sha}.tlkuid"]
        assert archive.read(companions[0]) == wagon.read_bytes()
        paths = [name for name in files if name.endswith("/profile.dat")]
        assert paths and all(archive.read(name) == dat for name in paths)
        authored = f"{root}/authored"
        placements, = json.loads(archive.read(f"{authored}/placements.json"))["profiles"]
        assert (placements["trains"], placements["vehicles"]) == (2, 2)
        rules = json.loads(archive.read(f"{authored}/programs.json"))
        rule, = rules["sessions"][0]["rules"]
        program, = rules["programs"]
        assert rule["programSha256"] == program["contentSha256"] == refs["reference"]
        assert rule["resolvedScriptAsset"] == "-3:10113:0" and rule["scriptClass"] == "TimeRateRule"
        assert rule["properties"]["timeraterule.hour"] == [5] and rule["properties"]["timeraterule.mins"] == [37]
    assert before == inventory(inputs)
    result = dict(passed=True, commands=commands, archiveSha256=digest(raw_archive), files=len(files),
                  sceneSha256=digest(scene_bytes), dataSha256=digest(dat), companionSha256=companion_sha,
                  ruleProgramSha256=program["contentSha256"], trains=2, vehicles=2,
                  inputsPreserved=len(before), identicalRepeat=True)
    (out / "result.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
    print(f"Passed {len(commands)} command cases; {len(files)} exact scene members in {primary}")


if __name__ == "__main__":
    main()
