"""Repack an independently authored fixture via both public CLI targets without image libraries."""

import argparse
import hashlib
import json
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory
from zipfile import ZipFile

from import_local_kuid98 import safe_member


def check(package, report):
    tool = Path(__file__).with_name("import_local_kuid98.py")
    checks = {}
    diagnostics = {}
    with ZipFile(package) as archive:
        original = json.loads(archive.read("package.json"))
        record, = original["assets"]
        files = {name: archive.read(name) for name in original["members"]}
    with TemporaryDirectory() as temp:
        root = Path(temp)
        for name, data in files.items():
            path = root / safe_member(name)
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(data)
        vehicle = root / safe_member(record["folder"])

        def run(target, folder):
            return subprocess.run([sys.executable, "-S", "-B", str(tool), "--prepared-traincar",
                                   "--package-folder" if folder else "--package", str(target), str(vehicle)],
                                  capture_output=True, text=True, timeout=45)

        for folder in (False, True):
            kind = "folder" if folder else "archive"
            target = root / ("output-folder" if folder else "output.tlkuid")
            process = run(target, folder)
            diagnostics[kind] = dict(exit=process.returncode, stderr=process.stderr.strip())
            checks[kind + " repacked"] = process.returncode == 0
            if process.returncode:
                continue
            if folder:
                result = {p.relative_to(target).as_posix(): p.read_bytes()
                          for p in target.rglob("*") if p.is_file()}
            else:
                with ZipFile(target) as archive:
                    result = {name: archive.read(name) for name in archive.namelist()}
            checks[kind + " descriptor"] = json.loads(result.pop("package.json")) == original
            checks[kind + " member bytes"] = result == files
        mesh = vehicle / "meshes.bin"
        data = mesh.read_bytes()
        mesh.write_bytes(bytes([data[0] ^ 1]) + data[1:])
        target = root / "changed.tlkuid"
        rejected = run(target, False)
        checks["changed mesh refused before publication"] = (
            rejected.returncode != 0 and "mesh bank differs" in rejected.stderr and not target.exists())
        mesh.write_bytes(data)
        # Exercise the alternative stored-bank checksum on the same prepared wagon.
        # This tests the packager's byte contract; no simulated train reads this donor.
        manifest = vehicle / "vehicle.json"
        alternate = json.loads(manifest.read_bytes())
        donor = vehicle / "donor.trc"
        donor.write_bytes(b"independently authored packaging checksum fixture")
        alternate.pop("nativePlacement")
        alternate["donor"] = {"bankSha256": hashlib.sha256(donor.read_bytes()).hexdigest()}
        manifest.write_text(json.dumps(alternate), encoding="utf-8")
        target = root / "with-donor.tlkuid"
        accepted = run(target, False)
        checks["matching donor bytes repacked"] = accepted.returncode == 0
        if accepted.returncode == 0:
            with ZipFile(target) as archive:
                checks["donor unchanged"] = archive.read(record["folder"] + "/donor.trc") == donor.read_bytes()
        donor.write_bytes(b"changed packaging checksum fixture")
        target = root / "damaged-donor"
        rejected = run(target, True)
        checks["changed donor refused before publication"] = (
            rejected.returncode != 0 and "donor differs" in rejected.stderr and not target.exists())
    report.write_text(json.dumps(dict(passed=all(checks.values()), checks=checks, diagnostics=diagnostics,
                                      memberCount=len(files), python=sys.version.split()[0],
                                      inputSha256=hashlib.sha256(package.read_bytes()).hexdigest()),
                                 indent=2) + "\n", encoding="utf-8")
    return all(checks.values())


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("package", type=Path)
    cli.add_argument("report", type=Path)
    args = cli.parse_args()
    if args.report.exists():
        cli.error("Choose a fresh result path")
    sys.exit(0 if check(args.package.resolve(), args.report) else 1)
