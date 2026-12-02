"""Exercise vehicle provenance when a source archive changes after asset discovery."""

import argparse
from contextlib import ExitStack
from hashlib import sha256
import json
from pathlib import Path
from tempfile import TemporaryDirectory

from check_classic_vehicle_source_cli98 import write_stored_cdp
from import_local_kuid98 import scan_cdp, scan_ja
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
    result = dict(passed=all(checks.values()), checks=checks)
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
