"""Compile and replay a private, nonactivating normal game-window check."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("runtime", type=Path)
    parser.add_argument("fixture", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--slot", choices=("left", "right"), default="right")
    parser.add_argument("--managed-runtime", type=Path, help="Numbered managed binaries when inherited native resources are staged elsewhere")
    args = parser.parse_args()
    runtime, fixture, output = (arg.resolve() for arg in (args.runtime, args.fixture, args.output))
    managed = args.managed_runtime.resolve() if args.managed_runtime else runtime
    output.mkdir()
    source = fixture / "minimap-window.generated.cs"
    dotnet = Path(os.environ["ProgramFiles"]) / "dotnet/dotnet.exe"
    compiler = dotnet.parent / "sdk/8.0.412/Roslyn/bincore/csc.dll"
    sdk_refs = dotnet.parent / "packs/Microsoft.NETCore.App.Ref/8.0.18/ref/net8.0"
    references = [f"-reference:{path}" for root in (sdk_refs, managed) for path in sorted(root.glob("*.dll"))]
    assets = runtime / "TrainzResources"
    app = output / "probe.dll"
    manifest = {"stage": str(runtime), "managed": str(managed), "sha256": {
        str(path): hashlib.sha256(path.read_bytes()).hexdigest()
        for path in (managed / "TrainzLab.dll", fixture / "fixture.json", source)}}
    (output / "pins.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    with (output / "compile.log").open("wb") as log:
        build = subprocess.run([dotnet, compiler, "-nologo", "-noconfig", "-target:exe", "-langversion:12.0",
                                "-nullable:enable", f"-out:{app}", *references, source],
                               stdout=log, stderr=subprocess.STDOUT, timeout=45)
    if build.returncode:
        return build.returncode
    env = dict(os.environ, BUILD93_PAYLOAD=str(runtime), B98_SCENERY_ASSETS=str(assets),
               B98_SCENERY_FIXTURE=str(fixture), B98_SCENERY_CASE="minimap",
               B98_SCENERY_STATE=str(output / "state"), B98_FUNCTIONAL_WINDOW_SLOT=args.slot,
               TRAINZLAB_GAMEPLAY_BACKEND="csharp", ALSOFT_DRIVERS="null")
    env["PATH"] = str(runtime / "runtimes/win-x64/native") + os.pathsep + env["PATH"]
    with (output / "run.log").open("wb") as log:
        run = subprocess.run([dotnet, "exec", "--runtimeconfig", managed / "TrainzLab.runtimeconfig.json",
                              "--depsfile", managed / "TrainzLab.deps.json", app, runtime, output],
                             stdout=log, stderr=subprocess.STDOUT, env=env, timeout=180)
    print("\n".join((output / "run.log").read_text(encoding="utf-8", errors="replace").splitlines()[-12:]))
    return run.returncode


if __name__ == "__main__":
    raise SystemExit(main())
