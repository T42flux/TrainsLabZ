"""Build an authored Classic route using only the standard-library host path."""

import argparse
from hashlib import sha256
import json
import os
from pathlib import Path
import struct
import sys


OPTIONAL_MODULES = ("stage_northbay", "stage_highland", "prepare_northbay", "prepare_highland",
                    "prepare_older_highland", "probe_northbay", "numpy", "PIL")
ORIGINAL_FILES = {".ja", ".cdp", ".so", ".tzarc"}


class BlockOptionalImports:
    def find_spec(self, fullname, path=None, target=None):
        if fullname.startswith(OPTIONAL_MODULES):
            raise ImportError(f"Source-only catalogue check tried to load {fullname}")


def block_original_files(event, args):
    if event != "open" or not isinstance(args[0], (str, bytes)):
        return
    if Path(os.fsdecode(args[0])).suffix.casefold() in ORIGINAL_FILES:
        raise RuntimeError(f"Source-only catalogue check tried to open {args[0]}")


def digest(path):
    return sha256(path.read_bytes()).hexdigest()


def trigger_config(user, content):
    def field(name, kind, value):
        label = name.encode() + b"\0"
        chunk = bytes([len(label)]) + label + bytes([kind]) + value
        return struct.pack("<I", len(chunk)) + chunk

    data = field("kuid", 13, struct.pack("<II", user, content))
    data += field("kind", 3, b"scenery\0") + field("class", 3, b"Trigger\0")
    data += field("username", 3, b"Fixture Trigger\0") + field("search-limit", 1, struct.pack("<I", 1))
    return struct.pack("<4sIII", b"ACS$", 1, 0, len(data)) + data


def check(root):
    sys.meta_path.insert(0, BlockOptionalImports())
    sys.addaudithook(block_original_files)
    from build_route_catalogues98 import main as build, read
    from import_local_kuid98 import source_folder
    from prepare_runtime_scene_miniature98 import write_native_banks
    from read_legacy_route_obs98 import HEADER, TRAILER

    assets = root / "TrainzResources"
    map_id = "classic-catalogue-host-fixture"
    route = assets / "maps" / map_id
    route.mkdir(parents=True)
    (route / "manifest.json").write_text(json.dumps(dict(id=map_id, sourceRoute=dict(kuid="971234:201000:0"))),
                                        encoding="utf-8")
    write_native_banks(route)
    name = b"Fixture Trigger\0"
    pose = struct.pack("<Bhh6f", 0, 0, 0, 220, 310, .2, 0, 0, 0)
    mount = struct.pack("<IB2fIIfI2B", 2, 1, 8, 12, 0, 1, 70, 1, 0, 0)
    body = struct.pack("<II", 3, 0xffffffff) + pose + struct.pack("<I", len(name)) + name + mount
    user, content = 971234, 201001
    actor = struct.pack("<I4sIII", 601, b"2Ost", content, user, len(body))
    (route / "native-source/route/mapfile.obs").write_bytes(HEADER + actor + body + TRAILER)
    track = route / "track.bin"
    track.write_bytes(b"TLTR" + struct.pack("<2I6f4I", 4, 2, 150, 0.2, -310, 450, 0.2, -310, 1, 0, 1, 0))
    original = {name: digest(route / name) for name in ("native-source/route/mapfile.obs", "authored_route.trk")}
    coverage_path = route / "import_coverage.json"
    coverage = read(coverage_path)
    coverage["sourceHashes"]["mapfile.obs"] = original["native-source/route/mapfile.obs"]
    coverage_path.write_text(json.dumps(coverage), encoding="utf-8")
    config = root / "authored-configs"
    trigger = config / source_folder((user, content, 0))
    trigger.mkdir(parents=True)
    (trigger / "config.chump").write_bytes(trigger_config(user, content))
    arguments = ["--assets", str(assets), "--map", map_id, "--configs", str(config)]
    assert build(arguments) == 0
    declaration_file = route / "route-catalogues.json"
    declaration = read(declaration_file)
    required = {"trackDirection", "trackTriggerRanges", "junctionTriggerRanges", "signalAdmission"}
    assert required <= declaration["catalogues"].keys()
    assert declaration["pending"] == {}
    for entry in declaration["catalogues"].values():
        assert digest(route / entry["file"]) == entry["sha256"]
    direction = read(route / "catalogues/track-direction.json")
    ledger = direction["maps"][map_id]
    assert ledger["records"] == 1 and ledger["roles"] == {"trigger": 1}
    saved, = ledger["instances"]
    assert saved["actor"] == 601 and saved["handle"] == 1 and saved["specSearchLimitMask"] == 0x08000000
    assert saved["primaryWindowWords"] == list(struct.unpack("<2I", struct.pack("<2f", 8, 12)))
    assert direction["nativeContract"]["mask"] == 0x08000000
    assert all(digest(route / name) == expected for name, expected in ledger["ledger"].items())
    receipt = read(route / "catalogues/build-receipt.json")
    assert receipt["trackDirection"]["nativeContractEvidence"] == "retained proof"
    scripts = read(route / "trackside_scripts.json")
    assert scripts["track_sha256"] == digest(track)
    owner, = scripts["objects"]
    assert owner["id"] == "native:route:601" and owner["host"] == {"source_handle": 1, "source_distance": 70, "facing": 1}
    windows = read(route / "catalogues/track-trigger-ranges.json")["maps"][map_id]["rows"]
    window, = windows
    assert window["routeId"] == owner["id"] and window["rangeWords"] == saved["primaryWindowWords"]

    admitted = digest(declaration_file)
    invalid_elf = root / "invalid-reference.bin"
    invalid_elf.write_bytes(b"A deliberately invalid reference file.\n")
    try:
        build(arguments + ["--elf", str(invalid_elf), "--replace"])
    except ValueError as error:
        assert str(error) == "Original native search-limit tag or typed Boolean branch differs"
    else:
        raise AssertionError("An explicitly supplied bad reference was admitted")
    assert digest(declaration_file) == admitted
    assert all(digest(route / name) == expected for name, expected in original.items())

    proof = dict(passed=True, python=sys.version.split()[0], map=map_id, original=original,
                 generated=sorted(declaration["catalogues"]), declarationSha256=admitted,
                 retainedContract=direction["nativeContract"], sourceOnlyImportGuard=True,
                 originalArchiveOpenGuard=True, rejectedInvalidExplicitElf=True, trigger=window)
    (root / "result.json").write_text(json.dumps(proof, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path, help="fresh directory for the authored fixture and its result")
    check(parser.parse_args().output)
