"""Replay the normal Windows scene ZIP inbox over independent cold game-owner loads."""

import argparse
from hashlib import sha256
import json
import os
from pathlib import Path
import subprocess


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("runtime", "stock", "fixture", "state", "output"):
        parser.add_argument(name, type=Path)
    parser.add_argument("mode", choices=("before", "after", "after-verified"))
    options = parser.parse_args()
    runtime, stock, fixture, state, output = (
        getattr(options, name).resolve() for name in ("runtime", "stock", "fixture", "state", "output")
    )
    output.mkdir()
    state.mkdir()
    source = Path(__file__).with_name("Build98WindowsSceneZipInboxProbe.cs").resolve()
    sdk = Path(os.environ["ProgramFiles"]) / "dotnet"
    dotnet = sdk / "dotnet.exe"
    csc = sdk / "sdk/8.0.412/Roslyn/bincore/csc.dll"
    refs = sdk / "packs/Microsoft.NETCore.App.Ref/8.0.18/ref/net8.0"
    probe = output / "probe.dll"
    references = [f"-reference:{file}" for root in (refs, runtime) for file in sorted(root.glob("*.dll"))]
    with (output / "compile.log").open("wb") as log:
        subprocess.run([dotnet, csc, "-nologo", "-noconfig", "-target:exe", "-langversion:12.0", "-nullable:enable",
                        f"-out:{probe}", *references, source], stdout=log, stderr=subprocess.STDOUT, check=True, timeout=45)
    phases = ("before",) if options.mode == "before" else (
        "add", "restart", "after-removal", "still-removed", "reimport", "after-reimport"
    )
    if options.mode == "after-verified":
        phases += ("raced-claim",)
    runs = []
    for phase in phases:
        receipt = output / f"{phase}.json"
        with (output / f"{phase}.log").open("wb") as log:
            run = subprocess.run([dotnet, "exec", "--runtimeconfig", runtime / "TrainzLab.runtimeconfig.json",
                                  "--depsfile", runtime / "TrainzLab.deps.json", probe, stock, state,
                                  receipt, fixture, phase], cwd=runtime, stdout=log, stderr=subprocess.STDOUT, timeout=90)
        if not receipt.is_file():
            raise RuntimeError(f"No {phase} result. See {output / (phase + '.log')}")
        runs.append(json.loads(receipt.read_bytes()))
        print(f"{phase}: {len(runs[-1]['checks'])} checks, process {runs[-1]['process']}", flush=True)
        if run.returncode or not runs[-1]["passed"]:
            print(runs[-1]["failure"], flush=True)
            break
    result = dict(passed=len(runs) == len(phases) and all(run["passed"] for run in runs),
                  runtime=str(runtime), stock=str(stock), fixture=str(fixture), state=str(state),
                  sourceSha256=sha256(source.read_bytes()).hexdigest(), fixtureSha256=sha256(fixture.read_bytes()).hexdigest(),
                  checks=sum(len(run["checks"]) for run in runs), phases=runs)
    (output / "result.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
    return 0 if result["passed"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
