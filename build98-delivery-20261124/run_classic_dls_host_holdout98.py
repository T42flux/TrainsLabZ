#!/usr/bin/env python3
"""Run the ordinary host importer on each frozen CDP in an isolated profile."""

import argparse
import hashlib
import json
from pathlib import Path
import sys
import tempfile


ROOT = Path(__file__).resolve().parents[1]


def digest(path):
    result = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            result.update(block)
    return result.hexdigest()


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("selection", type=Path)
    cli.add_argument("delivery", type=Path, help="Pinned delivery source folder")
    cli.add_argument("assets", type=Path, help="Stock TrainzResources directory")
    cli.add_argument("result", type=Path)
    args = cli.parse_args()
    delivery = args.delivery.resolve()
    sys.path[:0] = [str(delivery), *(str(ROOT / "TrainsLabZ" / relative)
                                    for relative in ("tools/content", "tools/research/scripts",
                                                     "artifacts/build92-fix2-20261105",
                                                     "artifacts/build92-fix2-20261105/vendor"))]
    import import_local_kuid98 as host

    selection = json.loads(args.selection.read_bytes())
    attempts = []
    for case in selection["cases"]:
        source = Path(case["path"])
        attempt = {"sha256": case["sha256"], "archive": str(source)}
        try:
            if source.stat().st_size != case["length"] or digest(source) != case["sha256"]:
                raise ValueError("Archive differs from selection.")
            with tempfile.TemporaryDirectory(prefix="classic-host-profile-", dir=args.result.parent) as state:
                attempt["rows"] = host.add_sources([source], Path(state), args.assets.resolve(), include_legacy=False)
        except host.SOURCE_ERRORS as error:
            attempt["error"] = f"{type(error).__name__}: {error}"
        attempts.append(attempt)
    files = {Path(module.__file__).resolve() for module in tuple(sys.modules.values())
             if getattr(module, "__file__", None) and Path(module.__file__).suffix == ".py"}
    roots = (delivery, (ROOT / "TrainsLabZ").resolve())
    receipt = {"selectionSha256": digest(args.selection), "python": sys.version,
               "importer": str(Path(host.__file__).resolve()), "importerSha256": digest(Path(host.__file__)),
               "modules": {str(path): digest(path) for path in sorted(files)
                           if any(path.is_relative_to(root) for root in roots)},
               "attempts": attempts}
    with args.result.open("x", encoding="utf-8") as output:
        json.dump(receipt, output, indent=2)
        output.write("\n")
    failed = sum("error" in attempt for attempt in attempts)
    print(f"{len(attempts)} original archive attempts; {failed} transport/test errors.")
    return int(failed != 0)


if __name__ == "__main__":
    raise SystemExit(main())
