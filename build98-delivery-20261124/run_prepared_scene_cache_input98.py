"""Run exact prepared archive and short-read folder cache controls."""

import argparse
from pathlib import Path
import os
import subprocess


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for field in ("runtime", "stock", "original", "output"):
        parser.add_argument(field, type=Path)
    parser.add_argument("--state-root", type=Path, help="Use a fresh same-volume location for a later game window")
    args = parser.parse_args()
    runtime, stock, original, output = [getattr(args, field).resolve() for field in ("runtime", "stock", "original", "output")]
    output.mkdir()
    state = args.state_root.resolve() if args.state_root else output / "state"
    state.mkdir()
    source = Path(__file__).with_name("Build98PreparedSceneCacheInputProbe.cs").resolve()
    sdk = Path(os.environ["ProgramFiles"]) / "dotnet"
    dotnet = sdk / "dotnet.exe"
    csc = sdk / "sdk/8.0.412/Roslyn/bincore/csc.dll"
    refs = sdk / "packs/Microsoft.NETCore.App.Ref/8.0.18/ref/net8.0"
    references = [f"-reference:{file}" for root in (refs, runtime) for file in sorted(root.glob("*.dll"))]
    probe = output / "probe.dll"
    with (output / "compile.log").open("wb") as log:
        subprocess.run([dotnet, csc, "-nologo", "-noconfig", "-target:exe", "-langversion:12.0", "-nullable:enable",
                        f"-out:{probe}", *references, source], check=True, timeout=45, stdout=log, stderr=subprocess.STDOUT)
    with (output / "run.log").open("wb") as log:
        result = subprocess.run([dotnet, "exec", "--runtimeconfig", runtime / "TrainzLab.runtimeconfig.json",
                                 "--depsfile", runtime / "TrainzLab.deps.json", probe, stock, original,
                                 state, output], cwd=runtime, timeout=120, stdout=log, stderr=subprocess.STDOUT)
    receipt = output / "result.json"
    print((receipt if receipt.is_file() else output / "run.log").read_text(encoding="utf-8"))
    return result.returncode


if __name__ == "__main__":
    raise SystemExit(main())
