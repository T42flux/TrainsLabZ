"""Run a bounded Edit Route rule check against an explicit Windows revision."""

import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("binary", type=Path)
    parser.add_argument("payload", type=Path)
    parser.add_argument("assets", type=Path)
    parser.add_argument("source", type=Path)
    parser.add_argument("state", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("map")
    parser.add_argument("phase", choices=("write", "reopen"))
    parser.add_argument("--slot", choices=("left", "center", "right"), default="center")
    arguments = parser.parse_args()
    binary, payload, assets, source, state, output = (
        path.resolve() for path in (arguments.binary, arguments.payload, arguments.assets,
                                    arguments.source, arguments.state, arguments.output))
    output.mkdir()
    sdk = Path(os.environ["ProgramFiles"]) / "dotnet"
    dotnet = sdk / "dotnet.exe"
    compiler = sdk / "sdk/8.0.412/Roslyn/bincore/csc.dll"
    system_references = sdk / "packs/Microsoft.NETCore.App.Ref/8.0.18/ref/net8.0"
    references = [f"-reference:{path}" for root in (system_references, binary)
                  for path in sorted(root.glob("*.dll"))]
    assembly = output / "probe.dll"
    def digest(path):
        return hashlib.sha256(path.read_bytes()).hexdigest()
    (output / "candidate.json").write_text(json.dumps({
        "binary": str(binary), "binarySha256": digest(binary / "TrainzLab.dll"), "payload": str(payload),
        "assets": str(assets), "source": str(source), "sourceSha256": digest(source),
        "state": str(state), "map": arguments.map, "phase": arguments.phase, "slot": arguments.slot,
    }, indent=2), encoding="utf-8")
    with (output / "build.log").open("wb") as log:
        compile_result = subprocess.run([
            dotnet, compiler, "-nologo", "-noconfig", "-target:exe", "-langversion:12.0",
            "-nullable:enable", f"-out:{assembly}", *references, source,
        ], stdout=log, stderr=subprocess.STDOUT, timeout=45)
    if compile_result.returncode:
        print((output / "build.log").read_text(encoding="utf-8", errors="replace"))
        return compile_result.returncode
    native = payload / "runtimes/win-x64/native"
    environment = dict(os.environ,
        BUILD93_PAYLOAD=str(payload), PATH=f"{native}{os.pathsep}{os.environ['PATH']}",
        B98_CLASSIC_LOCAL_SESSION_ASSETS=str(assets), B98_CLASSIC_LOCAL_SESSION_STATE=str(state),
        B98_CLASSIC_LOCAL_SESSION_MAP=arguments.map, B98_CLASSIC_LOCAL_SESSION_PHASE=arguments.phase,
        B98_FUNCTIONAL_WINDOW_SLOT=arguments.slot, TRAINZLAB_GAMEPLAY_BACKEND="csharp", ALSOFT_DRIVERS="null")
    try:
        with (output / "run.log").open("wb") as log:
            result = subprocess.run([
                dotnet, "exec", "--runtimeconfig", binary / "TrainzLab.runtimeconfig.json",
                "--depsfile", binary / "TrainzLab.deps.json", assembly, binary, output,
            ], env=environment, stdout=log, stderr=subprocess.STDOUT, timeout=220)
    except subprocess.TimeoutExpired:
        print(f"Timed out. See {output / 'run.log'}")
        return 124
    log_lines = (output / "run.log").read_text(encoding="utf-8", errors="replace").splitlines()
    print("\n".join(log_lines[-30:]))
    return result.returncode


if __name__ == "__main__":
    raise SystemExit(main())
