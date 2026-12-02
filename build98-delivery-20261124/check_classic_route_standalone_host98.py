"""Replay the public Classic route CLI without the legacy DAT oracle."""

import argparse
import hashlib
import importlib.metadata
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile


def sha256(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def run_cli(tree, fixture, assets, work, source, dependency_paths=()):
    env = {key: value for key, value in os.environ.items()
           if key.upper() not in {"PYTHONHOME", "PYTHONPATH", "PYTHONUSERBASE"}}
    if dependency_paths:
        env["PYTHONPATH"] = os.pathsep.join(map(str, dependency_paths))
    output = work / "output.zip"
    command = [
        sys.executable, "-B", "-s", str(tree / "build98-delivery-20261124/import_local_kuid98.py"),
        "--assets", str(assets), "--state-dir", str(work / "state"),
        "--route-environment", str(fixture / "second-environment.json"),
        "--route-track-materials", str(fixture / "track-materials.json"),
        "--package", str(output), *(str(fixture / name) for name in source),
    ]
    work.mkdir()
    result = subprocess.run(command, cwd=tree, env=env, check=False,
                            capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=120)
    (work / "stdout.log").write_text(result.stdout, encoding="utf-8")
    (work / "stderr.log").write_text(result.stderr, encoding="utf-8")
    return {"exitCode": result.returncode, "archiveSha256": sha256(output) if output.is_file() else None,
            "stderrLastLine": result.stderr.splitlines()[-1] if result.stderr.strip() else None,
            "pythonPath": [str(path) for path in dependency_paths]}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--frozen-source", type=Path, required=True)
    parser.add_argument("--fixture", type=Path, required=True)
    parser.add_argument("--assets", type=Path, required=True)
    parser.add_argument("--decoder", type=Path, required=True, help="Parent directory of the existing cdpunpack package")
    parser.add_argument("--legacy-python-adapters", type=Path, required=True,
                        help="Existing Python adapter directory for the baseline failure control")
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    tree = args.frozen_source.resolve()
    fixture = args.fixture.resolve()
    assets = args.assets.resolve()
    decoder = args.decoder.resolve()
    oracle = args.legacy_python_adapters.resolve()
    out = args.out.resolve()
    changes = ("classic_scenery_sounds98.py", "prepare_fresh_session_bundles98.py")
    delivery = Path(__file__).resolve().parent
    known_zip = fixture / "mill-cut-and-depot.zip"
    loose = ("second-map", "second-profile", "second-paint")
    archive = ("mill-pair.cdp2",)
    out.mkdir()
    expected_zip = sha256(known_zip)
    checks = {
        "oldLoose": run_cli(tree, fixture, assets, out / "old-loose", loose),
        "oldLooseWithDecoder": run_cli(tree, fixture, assets, out / "old-with-decoder", loose, (decoder, oracle)),
    }
    with tempfile.TemporaryDirectory(prefix="tl-route-host-") as scratch:
        patched = Path(scratch) / "source"
        shutil.copytree(tree, patched)
        for name in changes:
            shutil.copyfile(delivery / name, patched / delivery.name / name)
        checks["newLoose"] = run_cli(patched, fixture, assets, out / "new-loose", loose)
        checks["newCdp2"] = run_cli(patched, fixture, assets, out / "new-cdp2", archive, (decoder,))
    passed = (
        checks["oldLoose"]["exitCode"] != 0 and checks["oldLoose"]["archiveSha256"] is None
        and "cdpunpack" in (checks["oldLoose"]["stderrLastLine"] or "")
        and checks["oldLooseWithDecoder"]["exitCode"] != 0 and checks["oldLooseWithDecoder"]["archiveSha256"] is None
        and "libtrainz_ang1gs.so" in (checks["oldLooseWithDecoder"]["stderrLastLine"] or "")
        and all(checks[key]["exitCode"] == 0 and checks[key]["archiveSha256"] == expected_zip
                for key in ("newLoose", "newCdp2"))
    )
    receipt = {
        "passed": passed, "python": sys.version.split()[0],
        "requirements": {name: importlib.metadata.version(name) for name in ("numpy", "Pillow")},
        "frozenManifestSha256": sha256(tree / "source-manifest.json"),
        "changedSourceSha256": {name: sha256(delivery / name) for name in changes},
        "authoredFixtureSha256": sha256(fixture / archive[0]), "expectedZipSha256": expected_zip, "checks": checks,
    }
    (out / "result.json").write_text(json.dumps(receipt, indent=2) + "\n", encoding="utf-8")
    print(f"{'PASS' if passed else 'FAIL'} {out / 'result.json'}")
    return 0 if passed else 1


if __name__ == "__main__":
    raise SystemExit(main())
