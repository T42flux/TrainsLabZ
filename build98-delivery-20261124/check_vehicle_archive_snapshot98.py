"""Exercise vehicle provenance when a source archive changes after asset discovery."""

import argparse
from contextlib import ExitStack
import gc
from hashlib import sha256
import json
from pathlib import Path
import shutil
import struct
from tempfile import TemporaryDirectory
import tracemalloc

from check_classic_vehicle_source_cli98 import write_stored_cdp
from import_local_kuid98 import scan_cdp, scan_folder, scan_ja
from local_ja_member_isolation98 import write_ja
from prepare_powered_vehicle98 import PreparedSource


def run(source, output):
    checks = {}
    with TemporaryDirectory() as directory:
        root = Path(directory)
        for extension in ("cdp2", "ja"):
            archive = root / ("vehicles." + extension)
            if extension == "cdp2":
                write_stored_cdp(source, archive)
            else:
                write_ja(archive, [(p.relative_to(source).as_posix(), p.read_bytes(), False)
                                   for p in sorted(source.rglob("*")) if p.is_file()])
            original = sha256(archive.read_bytes()).hexdigest()
            with ExitStack() as scope:
                errors = []
                owners = list(scan_cdp(archive, errors) if extension == "cdp2"
                              else scan_ja(archive, scope, errors=errors))
                cars = [row for row in owners if row.kind == "traincar"]
                if errors or len(cars) != 2:
                    raise ValueError(f"{extension}: expected both authored cars, errors={errors}")
                prepared = [PreparedSource(car, root / f"{extension}-{i}") for i, car in enumerate(cars)]
                checks[extension + " initially pins both cars to the source archive"] = all(
                    car.provenance()["archiveSha256"] == original for car in prepared)
                # Both cars are already extracted. Change only this private copy on disk.
                with archive.open("ab") as stream:
                    stream.write(b"changed after extraction")
                for i, car in enumerate(prepared):
                    try:
                        retained = car.provenance()["archiveSha256"] == original
                    except ValueError as error:
                        retained = "archive changed" in str(error).lower()
                    checks[f"{extension} car {i} avoids attributing old members to new bytes"] = retained
        # A route CDP can contain many assets while only a few are selected.
        # Keep discovery proportional to one archive plus the parsed configs.
        expanded = root / "large-source"
        shutil.copytree(source, expanded)
        owners = sorted(path.parent for path in expanded.rglob("config.chump"))
        padding = bytes(range(256)) * 4096
        for owner in owners:
            (owner / "fixture-payload.bin").write_bytes(padding)
        archive = root / "many-members.cdp"
        write_stored_cdp(expanded, archive)
        gc.collect()
        errors = []
        tracemalloc.start()
        try:
            scanned = list(scan_cdp(archive, errors))
            _, peak = tracemalloc.get_traced_memory()
        finally:
            tracemalloc.stop()
        checks["multi-owner discovery uses less than three archive lengths"] = peak < archive.stat().st_size * 3
        extracted = root / "selected"
        scanned[-1].extract(extracted)
        checks["selected late member retains all payload bytes"] = (
            not errors and len(scanned) == len(owners) and (extracted / "fixture-payload.bin").read_bytes() == padding)
        allocation = dict(archiveBytes=archive.stat().st_size, peakPythonBytes=peak, owners=len(scanned))
        # Vehicle source folders also contain large texture and mesh members.
        large_member = owners[-1] / "fixture-payload.bin"
        expected_hash = sha256()
        with large_member.open("wb") as stream:
            for _ in range(8):
                stream.write(padding)
                expected_hash.update(padding)
        loose = PreparedSource(scan_folder(owners[-1]), root / "large-extracted")
        tracemalloc.start()
        try:
            member = loose.provenance()["members"][large_member.name]
            _, hash_peak = tracemalloc.get_traced_memory()
        finally:
            tracemalloc.stop()
        checks["large member hash matches source bytes without loading the whole file"] = (
            member == {"sha256": expected_hash.hexdigest(), "bytes": large_member.stat().st_size}
            and hash_peak < 3 * 1024 * 1024)
        allocation.update(memberBytes=large_member.stat().st_size, memberHashPeakBytes=hash_peak)
        # Damage the last outer asset extent, leaving the earlier entries intact.
        damaged = bytearray(archive.read_bytes())
        cursor = 16 + 6 + len(b"assets\0")
        for _ in range(len(owners) - 1):
            cursor += 4 + struct.unpack_from("<I", damaged, cursor)[0]
        struct.pack_into("<I", damaged, cursor, len(damaged))
        broken_archive = root / "damaged-table.cdp"
        broken_archive.write_bytes(damaged)
        exposed = []
        try:
            for item in scan_cdp(broken_archive, []):
                exposed.append(item.key)
        except ValueError as error:
            checks["broken final table entry exposes no partial owners"] = (
                "tag bounds" in str(error) and not exposed)
        else:
            checks["broken final table entry exposes no partial owners"] = False
    result = dict(passed=all(checks.values()), checks=checks, discovery=allocation)
    with output.open("x", encoding="utf-8") as stream:
        json.dump(result, stream, indent=2)
    print(json.dumps(result))
    return result["passed"]


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    raise SystemExit(0 if run(args.source, args.output) else 1)
