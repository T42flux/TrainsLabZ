"""Exercise ordinary rolling-stock import with independently authored source and comparison packages."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
import shutil
import struct
import subprocess
import sys
from zipfile import ZipFile

from import_local_kuid98 import chunks, folder_key, label, source_folder
from make_local_kuid_fixture98 import create


def digest(data):
    return sha256(data).hexdigest()


def write_stored_cdp(source, target):
    """Encode the authored binary configs and loose payloads with CDP's stored LZSS mode."""
    def field(name, kind, data):
        key = name.encode("utf-8") + b"\0"
        body = bytes([len(key)]) + key + bytes([kind]) + data
        return struct.pack("<I", len(body)) + body

    def files(folder):
        children = []
        for path in sorted(folder.iterdir()):
            if path.is_dir():
                children.append(field(path.name, 0, files(path)))
            elif path.name != "config.chump":
                data = path.read_bytes()
                children.append(field(path.name, 4, struct.pack("<I", len(data)) + b"\0" + data))
        return b"".join(children)

    owners = []
    for cfg in sorted(source.rglob("config.chump")):
        key = folder_key(cfg.parent.name)
        owner = cfg.read_bytes()[16:] + field("compression", 3, b"LZSS\0") + field("files", 0, files(cfg.parent))
        owners.append(field("kuid2:" + label(key), 0, owner))
    data = field("assets", 0, b"".join(owners))
    target.write_bytes(b"ACS$" + struct.pack("<III", 1, 0, len(data)) + data)


def run(assets, fixture, output):
    tool = Path(__file__).with_name("import_local_kuid98.py")
    output.mkdir()
    checks = {}
    raw_source = fixture / "source"
    source_hashes = {p: digest(p.read_bytes()) for p in raw_source.rglob("*") if p.is_file()}

    def command(tag, *arguments):
        proc = subprocess.run([sys.executable, "-B", str(tool), "--assets", str(assets), *map(str, arguments)],
                              capture_output=True, text=True, timeout=180)
        (output / (tag + ".log")).write_text(proc.stdout + proc.stderr, encoding="utf-8")
        if proc.returncode:
            raise ValueError(f"{tag}: {proc.stderr}")
        return json.loads(proc.stdout)["assets"]

    def verify_zip(path):
        with ZipFile(path) as archive:
            desc = json.loads(archive.read("package.json"))
            members = {n: archive.read(n) for n in archive.namelist() if n != "package.json"}
        assert {n: {"size": len(b), "sha256": digest(b)} for n, b in members.items()} == desc["members"]
        return desc, members

    first = output / "original-pair.tlkuid"
    rows = command("original-pair", "--package", first, raw_source)
    desc, members = verify_zip(first)
    checks["both ordinary traincars prepared"] = len(desc["assets"]) == 2 and sum(r["status"] == "prepared" for r in rows) == 2
    checks["shared engine and trucks reported"] = sum(
        r["status"] == "included-with-vehicle" and len(r["includedInVehicles"]) == 2 for r in rows) == 2
    reference_members = {}
    for package in (fixture / "packages").glob("*.tlkuid"):
        _, captured = verify_zip(package)
        reference_members.update(captured)
    checks["all earlier prepared vehicle bytes reproduced"] = members == reference_members
    cdp = output / "authored-pair.cdp2"
    write_stored_cdp(raw_source, cdp)
    from_cdp = output / "cdp-pair.tlkuid"
    command("cdp-import", "--package", from_cdp, cdp)
    cdp_desc, cdp_members = verify_zip(from_cdp)
    checks["CDP2 matches loose source assets"] = cdp_desc["assets"] == desc["assets"]
    checks["CDP2 matches every geometry, texture and original member"] = (
        cdp_members.keys() == members.keys() and
        all(cdp_members[name] == data for name, data in members.items() if not name.endswith("/vehicle.json")))
    cdp_sha = digest(cdp.read_bytes())
    manifests = [json.loads(data) for name, data in cdp_members.items() if name.endswith("/vehicle.json")]
    checks["both manifests pin the actual input CDP2"] = len(manifests) == 2 and all(
        owner["archiveSha256"] == cdp_sha for manifest in manifests for owner in manifest["sources"].values())

    # Assign new KUIDs only in typed KUID fields of these project-authored configs.
    # Geometry, source textures and numerical physics fields remain the same.
    fresh = output / "new-source"
    for cfg in sorted(raw_source.rglob("config.chump")):
        old_key = folder_key(cfg.parent.name)
        dest = fresh / source_folder((old_key[0], old_key[1] + 210000, old_key[2]))
        shutil.copytree(cfg.parent, dest)
        def rekey(blob):
            rebuilt = bytearray()
            for _, kind, value, encoded in chunks(blob):
                if kind == 0:
                    value = rekey(value)
                elif kind == 13:
                    version_user, content = struct.unpack("<II", value)
                    value = struct.pack("<II", version_user, content + 210000)
                rebuilt.extend(encoded[:len(encoded) - len(value)] if value else encoded)
                rebuilt.extend(value)
            return bytes(rebuilt)
        original = cfg.read_bytes()
        (dest / "config.chump").write_bytes(original[:16] + rekey(original[16:]))
    create(fresh)
    packed = output / "mixed.tlkuid"
    rows = command("mixed", "--package", packed, fresh)
    desc, members = verify_zip(packed)
    kinds = sorted(r["kind"] for r in desc["assets"])
    checks["unseen diesel, wagon, scenery, paint and spline"] = kinds == ["groundtexture", "scenery", "track", "traincar", "traincar"]
    folder = output / "mixed-folder"
    command("mixed-folder", "--package-folder", folder, fresh)
    folder_members = {p.relative_to(folder).as_posix(): p.read_bytes() for p in folder.rglob("*") if p.is_file()}
    checks["document folder matches ZIP"] = json.loads(folder_members.pop("package.json")) == desc and folder_members == members
    state = output / "state"
    installed = command("install", "--state-dir", state, fresh)
    repeated = command("repeat", "--state-dir", state, fresh)
    checks["fresh direct install"] = sum(row["status"] == "installed" for row in installed) == len(kinds)
    checks["repeat preserves all installed assets"] = sum(row["status"] == "duplicate" for row in repeated) == len(kinds)
    passive, = (r for r in desc["assets"] if r["kind"] == "traincar" and "passive" in r["name"].lower())
    key = (passive["user"], passive["content"], passive["version"])
    single = output / "passive.tlkuid"
    command("selected", "--vehicle", label(key), "--package", single, fresh)
    single_desc, single_members = verify_zip(single)
    checks["exact single selection matches mixed batch"] = (
        single_desc["assets"] == [passive] and single_members == {n: b for n, b in members.items() if n.startswith(passive["folder"] + "/")})
    missing = output / "missing-input.tlkuid"
    refused = command("missing", "--package", missing, fresh / source_folder(key))
    checks["missing dependency produces no package"] = (
        len(refused) == 1 and refused[0]["status"] == "conversion-failed" and not missing.exists())
    checks["original inputs preserved"] = all(digest(p.read_bytes()) == h for p, h in source_hashes.items())
    result = dict(passed=all(checks.values()), checks=checks, members=len(members), assets=desc["assets"],
                  referenceMembers=len(reference_members), mixedSha256=digest(packed.read_bytes()))
    (output / "result.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
    return result["passed"]


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--assets", required=True, type=Path)
    parser.add_argument("--fixture", required=True, type=Path)
    parser.add_argument("--out", required=True, type=Path)
    args = parser.parse_args()
    sys.exit(0 if run(args.assets.resolve(), args.fixture.resolve(), args.out.resolve()) else 1)
