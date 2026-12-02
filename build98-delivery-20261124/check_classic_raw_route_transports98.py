"""Replay ordinary Windows startup and the exact generated Android picker without a window."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
import subprocess

from check_classic_raw_route_native98 import HERE, PROGRAM
from probe_android_classic_general_cdp98 import extract


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("runtime", type=Path)
    parser.add_argument("activity", type=Path)
    parser.add_argument("stock", type=Path)
    parser.add_argument("fixture", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--state-root", type=Path, help="Fresh isolated state root on the stock assets' volume")
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--baseline", action="store_true")
    mode.add_argument("--windows-only", action="store_true")
    mode.add_argument("--seed-windows", action="store_true", help="Seed a fresh Windows game state with just the authored CDP2")
    args = parser.parse_args()
    if args.seed_windows and args.state_root is None:
        parser.error("--seed-windows requires a fresh --state-root game state")
    args.output.mkdir()
    states = args.state_root or args.output
    if args.state_root is not None:
        states.mkdir(parents=args.seed_windows)
    activity = args.activity.read_text(encoding="utf-8-sig")
    dispatch = extract(activity, "    private void CopyPreparedKuidFolder98(", "    private void ShowLocalKuidPickerFailure98(")
    if not args.windows_only and args.baseline == ("TrainzLab.ClassicRouteImport.Stock98" in dispatch):
        parser.error("Use the exact generated Activity matching the raw route baseline or implementation.")
    if not (args.baseline or args.windows_only) and (dispatch.count("AppContext.GetData(\"TrainzLab.ClassicRouteImport.Stock98\")") != 2 or
            activity.count('AppContext.SetData("TrainzLab.ClassicRouteImport.Stock98", deployment.AssetRoot);') != 1):
        parser.error("Generated route picker must pass the immutable stock root in both transports.")
    template = (HERE / "Build98AndroidClassicSafProbe.cs").read_text(encoding="utf-8-sig")
    marker = "    private sealed record AppDirectory"
    if template.count(marker) != 1:
        raise ValueError("Shared picker provider stub boundary differs.")
    stub = template[template.index(marker):].replace("private sealed", "internal sealed", 2)
    stub = stub.replace("        // GENERATED_SAF_METHODS", dispatch)
    shim = args.output / "Picker.generated.cs"
    namespaces = ("System", "System.Collections.Generic", "System.Linq", "System.IO", "System.Threading",
                  "System.Threading.Tasks", "Android.Content")
    shim.write_text("\n".join(f"global using {name};" for name in namespaces) +
                    "\ninternal static class RawRouteSaf\n{\n" + stub, encoding="utf-8")
    runner = args.output / "route-transport.dll"
    dotnet = PROGRAM / "dotnet.exe"
    runtime = args.runtime.resolve()
    compiler = PROGRAM / "sdk/8.0.412/Roslyn/bincore/csc.dll"
    refs = sorted((PROGRAM / "packs/Microsoft.NETCore.App.Ref/8.0.18/ref/net8.0").glob("*.dll"))
    refs.append(runtime / "TrainzLab.dll")
    compile_cmd = [dotnet, compiler, "-nologo", "-noconfig", "-target:exe", "-langversion:12.0", "-nullable:enable",
                   f"-out:{runner}", *(f"-reference:{ref}" for ref in refs), shim, HERE / "Build98ClassicRawRouteTransportProbe.cs"]
    run(compile_cmd, args.output / "compile.log", 45)
    command = [dotnet, "exec", "--runtimeconfig", runtime / "TrainzLab.runtimeconfig.json",
               "--depsfile", runtime / "TrainzLab.deps.json", runner]
    phases = ("baseline",) if args.baseline else ("queue", "cold")
    if args.windows_only:
        phases = ("queue-windows", "cold-windows")
    if args.seed_windows:
        phases = ("seed-windows",)
    for phase in phases:
        run([*command, phase, args.stock, args.fixture, args.output, states], args.output / f"{phase}.log", 240)
    (args.output / "binding.json").write_text(json.dumps(dict(
        activity=str(args.activity.resolve()), activitySha256=sha256(args.activity.read_bytes()).hexdigest(),
        runtime=str(runtime), runtimeSha256=sha256((runtime / "TrainzLab.dll").read_bytes()).hexdigest(),
        fixtureSha256=sha256((args.fixture / "fixture.json").read_bytes()).hexdigest(),
        baseline=args.baseline, windowsOnly=args.windows_only, seedWindows=args.seed_windows, stateRoot=str(states.resolve())),
        indent=2) + "\n", encoding="utf-8")


def run(command, log, limit):
    with log.open("wb") as output:
        result = subprocess.run(command, stdout=output, stderr=subprocess.STDOUT, timeout=limit)
    if result.returncode:
        raise SystemExit("\n".join(log.read_text(encoding="utf-8", errors="replace").splitlines()[-16:]))


if __name__ == "__main__":
    main()
