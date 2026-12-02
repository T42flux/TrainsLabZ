"""Check family conflicts through the raw mixed exporter and direct local source installers."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
import shutil
import subprocess
import sys
from zipfile import ZipFile

from import_local_kuid98 import SCHEMA, chunks, folder_key, label, source_folder
from probe_classic_direct_product_queue98 import ku


HERE = Path(__file__).resolve().parent
USER = 8123456
CAR = (USER, 403171, 2)
ALTERNATE = (USER, 403171, 3)
OTHER_CAR = (USER, 403174, 2)
SCENERY = (USER, 193002, 2)
OTHER = {OTHER_CAR, SCENERY, (USER, 193001, 2), (USER, 193003, 2)}


def tree(root):
    return {path.relative_to(root).as_posix(): sha256(path.read_bytes()).hexdigest()
            for path in root.rglob("*") if path.is_file() and path.name != "import.lock"}


def source(root, key):
    found = root / source_folder(key)
    assert folder_key(found.name) == key and found.is_dir(), found
    return found


def variant(root, existing, new_key, binary):
    folder = root / source_folder(new_key)
    shutil.copytree(existing, folder)
    if binary:
        config = folder / "config.chump"
        old = config.read_bytes()
        body = bytearray(old[:16])
        changed = False
        for name, kind, value, encoded in chunks(old[16:]):
            if name == "kuid" and kind == 13:
                body.extend(encoded[:-len(value)])
                body.extend(ku(new_key))
                changed = True
            else:
                body.extend(encoded)
        assert changed and len(body) == len(old)
        config.write_bytes(body)
    else:
        config = folder / "config.txt"
        text = config.read_bytes()
        assert b"<kuid2:8123456:193002:2>" in text
        config.write_bytes(text.replace(b"<kuid2:8123456:193002:2>",
                                        ("<kuid2:" + label(new_key) + ">").encode("ascii"), 1))
    return folder


def verify(fixture, assets, output, baseline):
    output.mkdir()
    raw = fixture / "new-source"
    original = tree(raw)
    alternate = variant(output / "alternate", source(raw, CAR), ALTERNATE, True).parent.parent
    scenery_revision = variant(output / "same-family-scenery", source(raw, SCENERY), ALTERNATE, False).parent.parent
    scenery_exact = variant(output / "exact-scenery", source(raw, SCENERY), CAR, False).parent.parent
    checks = {}
    invocations = {}

    def run(name, *args, standalone=False):
        tool = "prepare_powered_vehicle98.py" if standalone else "import_local_kuid98.py"
        arguments = [sys.executable, "-B", str(HERE / tool)]
        if not standalone:
            arguments.extend(("--assets", str(assets)))
        arguments.extend(map(str, args))
        result = subprocess.run(arguments, capture_output=True, text=True, encoding="utf-8")
        (output / f"{name}.stdout").write_text(result.stdout, encoding="utf-8")
        (output / f"{name}.stderr").write_text(result.stderr, encoding="utf-8")
        payload = json.loads(result.stdout) if result.returncode == 0 else {}
        invocations[name] = {"code": result.returncode, "assets": payload.get("assets", []),
                             "error": result.stderr.strip()}
        return result, payload.get("assets", [])

    def rows(archive):
        with ZipFile(archive) as package:
            descriptor = json.loads(package.read("package.json"))
            return {(value["user"], value["content"], value["version"]): value["kind"] for value in descriptor["assets"]}

    control = output / "distinct.tlkuid"
    result, _ = run("distinct", "--package", control, raw)
    expected = OTHER | {CAR}
    checks["valid mixed control retains two cars and three ordinary assets"] = result.returncode == 0 and set(rows(control)) == expected

    for name, competing in (("two-cars", alternate), ("car-ordinary-revision", scenery_revision), ("car-ordinary-exact", scenery_exact)):
        target = output / f"{name}.tlkuid"
        result, statuses = run(name, "--package", target, raw, competing)
        checks[name + " retains only unrelated package members"] = result.returncode == 0 and target.is_file() and set(rows(target)) == OTHER
        checks[name + " reports both conflicting sources"] = len([item for item in statuses if item.get("status") == "family-conflict"]) == 2

    state = output / "installed-car"
    result, _ = run("first-car", "--powered-vehicle", label(CAR), "--state-dir", state, raw)
    checks["initial direct selection succeeds"] = result.returncode == 0
    installed = tree(state)
    result, _ = run("repeat-car", "--powered-vehicle", label(CAR), "--state-dir", state, raw)
    checks["byte-identical direct repeat stays idempotent"] = result.returncode == 0 and installed == tree(state)
    result, _ = run("direct-second-revision", "--powered-vehicle", label(ALTERNATE), "--state-dir", state, raw, alternate)
    checks["direct selected second revision refuses before publication"] = result.returncode != 0 and installed == tree(state)
    result, _ = run("standalone-second-revision", "--source", raw, "--source", alternate, "--vehicle", label(ALTERNATE),
                    "--state-dir", state, standalone=True)
    checks["standalone powered installer applies the identical family guard"] = result.returncode != 0 and installed == tree(state)
    unmodified = tree(state)
    result, reports = run("ordinary-over-car", "--state-dir", state, scenery_exact)
    checks["ordinary exact KUID cannot replace an installed car"] = len(reports) == 1 and reports[0].get("status") == "family-conflict" and unmodified == tree(state)

    ordinary = output / "installed-ordinary"
    result, _ = run("first-ordinary", "--state-dir", ordinary, scenery_revision)
    checks["independent ordinary source can install by itself"] = result.returncode == 0 and "UserData/assets-index.json" in tree(ordinary)
    installed = tree(ordinary)
    result, _ = run("direct-car-over-ordinary", "--powered-vehicle", label(CAR), "--state-dir", ordinary, raw)
    checks["direct car refuses an installed ordinary revision without writing"] = result.returncode != 0 and installed == tree(ordinary)
    installed = tree(ordinary)
    result, reports = run("mixed-direct-preserves-unrelated", "--state-dir", ordinary, raw)
    checks["raw install preserves ordinary owner and publishes unrelated car and assets"] = (
        result.returncode == 0 and any(row.get("kuid") == label(CAR) and row.get("status") == "family-conflict" for row in reports)
        and any(row.get("kuid") == label(OTHER_CAR) and row.get("status") == "installed" for row in reports)
        and all(tree(ordinary).get(name) == hash_ for name, hash_ in installed.items()
                if name != "UserData/assets-index.json"))
    exact_ordinary = output / "installed-exact-ordinary"
    result, _ = run("first-exact-ordinary", "--state-dir", exact_ordinary, scenery_exact)
    before = tree(exact_ordinary)
    result, _ = run("direct-car-over-exact-ordinary", "--powered-vehicle", label(CAR), "--state-dir", exact_ordinary, raw)
    checks["direct car refuses an ordinary owner of the same exact KUID"] = result.returncode != 0 and before == tree(exact_ordinary)

    portable = output / "portable-provider"
    user_data = portable / "UserData"
    user_data.mkdir(parents=True)
    leaf = label(CAR).replace(":", "-")
    folder = "vehicles/.portable/" + leaf
    provider = user_data / "local" / folder
    index = user_data / "assets-index.json"
    registration = dict(user=CAR[0], content=CAR[1], version=CAR[2], kind="traincar",
                        name="Fixture orchard diesel", folder=folder, converted=folder, dependencies=[])
    index.write_text(json.dumps({"schema": SCHEMA, "assets": [registration]}), encoding="utf-8")
    dependent_source = output / "car-dependent-source"
    dependent = variant(dependent_source, source(raw, SCENERY), (USER, SCENERY[1], 3), False)
    with (dependent / "config.txt").open("ab") as writable:
        writable.write(f"\nkuid-table {{ car <kuid2:{label(CAR)}> }}\n".encode("ascii"))

    def dependency_case(name, expected, direct=False, provider_state=portable):
        target = output / f"{name}.tlkuid"
        saved = tree(provider_state)
        command = ["--state-dir", provider_state]
        if not direct:
            command.extend(("--package", target))
        response, reports = run(name, *command, dependent)
        checks[name] = (response.returncode == 0 and len(reports) == 1 and reports[0]["status"] == expected
                        and (expected != "missing-dependencies" or reports[0]["missing"] == [label(CAR)])
                        and (target.exists() == (expected == "prepared")) and tree(provider_state) == saved)

    dependency_case("registered but unavailable direct provider", "missing-dependencies", direct=True)
    dependency_case("registered but unavailable export provider", "missing-dependencies")
    result, _ = run("missing-registered-family", "--powered-vehicle", label(ALTERNATE), "--state-dir", portable, raw, alternate)
    checks["a missing registered traincar still reserves its family"] = result.returncode != 0 and not provider.exists()
    shutil.copytree(state / "UserData/local/vehicles" / leaf, provider)
    dependency_case("verified registered export provider", "prepared")
    registered = tree(portable)
    result, _ = run("repeat-indexed-car", "--powered-vehicle", label(CAR), "--state-dir", portable, raw)
    checks["an exact indexed vehicle is reused without another physical owner"] = result.returncode == 0 and registered == tree(portable)
    unregistered = output / "unregistered-provider"
    shutil.copytree(provider, unregistered / "UserData/local" / folder)
    dependency_case("unregistered portable data is not a provider", "missing-dependencies", provider_state=unregistered)
    checks["original source tree is unchanged"] = tree(raw) == original

    payload = {"passed": all(checks.values()), "baseline": baseline, "checks": checks, "commands": invocations,
               "sources": {"fixture": str(fixture), "memberCount": len(original)}}
    (output / "result.json").write_text(json.dumps(payload, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({"passed": payload["passed"], "failed": [name for name, ok in checks.items() if not ok]}))
    return (not payload["passed"]) if baseline else payload["passed"]


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("fixture", type=Path)
    parser.add_argument("assets", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--baseline", action="store_true", help="Retain an expected failed pre-fix result")
    args = parser.parse_args()
    raise SystemExit(0 if verify(args.fixture, args.assets, args.output, args.baseline) else 1)
