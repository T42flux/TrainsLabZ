"""Exercise direct prepared scene transport and the original authored session window."""

import argparse
from hashlib import sha256
import json
import os
from pathlib import Path
import shutil
import subprocess

from prepare_r710_classic_drive_checks98 import ACTIVATION, HERE, replace


def window_source(output):
    source = (HERE / "Build98PreparedAuthoredSessionWindowProbe.cs").read_text(encoding="utf-8-sig")
    source = replace(source, "            window = new TrainzLabWindow",
                     "            using var activation = new StockActivationGuard();\n            window = new TrainzLabWindow")
    source = replace(source, '            Call(window, "OnLoad");', '            Call(window, "OnLoad");\n            RequireBackground();')
    source = replace(source, "    private static void Show(TrainzLabWindow window)",
                     ACTIVATION + '\n    [DllImport("user32.dll")]\n'
                     "    private static extern uint GetWindowThreadProcessId(nint window, out uint process);\n"
                     "    private static void Show(TrainzLabWindow window)")
    source = replace(source, '        Require(handle != 0 && SystemParametersInfoW(48, 0, out _, 0), "Cannot locate the owned test window.");',
                     '        Require(handle != 0 && GetWindowThreadProcessId(handle, out uint owner) != 0 &&\n'
                     '            owner == Environment.ProcessId, "Cannot locate the owned test window.");\n'
                     "        ProtectStockWindow(handle);")
    source = replace(source, '        int x = Environment.GetEnvironmentVariable("B98_FUNCTIONAL_WINDOW_SLOT") == "left" ? work.Left + 12 : work.Right - width - 12;',
                     "        int x = work.Left + (work.Right - work.Left - width) / 2;")
    source = replace(source, '            Require(phase is "edit" or "resume" or "direct" or "author-vehicle",',
                     '            Require(phase is "edit" or "resume" or "direct" or "author-vehicle" or "remove",')
    source = replace(source, '            if (phase == "resume")', '''            if (phase == "remove")
            {
                var previous = JsonSerializer.Deserialize<DriverEvidence>(File.ReadAllBytes(evidence))!;
                string folder = Path.Combine(state, "UserData", "editing", "kuid-inbox", "chosen-folder");
                string marker = Path.Combine(folder, "scene.json");
                Require(previous.Process != Environment.ProcessId && previous.Package == package &&
                    previous.Assembly == assembly && previous.Digest == Hash(previous.Path) && Hash(marker) == package,
                    "Removal needs the exact mounted package and existing F2 checkpoint from another process.");
                Click("main-content");
                Until("Imported Content finishes reading the installed routes", () =>
                    Control("imported98-section-5") is not null &&
                    Get(window, "_importedInventory98") is not null && Get(window, "_importedRead98") is null);
                Click("imported98-section-5");
                Click("imported98-details-971234:200001:0");
                Require(Get(window, "_importedSelected98") is TrainzLab.Assets.ImportedContentRow98
                    { Kuid: "971234:200001:0", Section: "Routes", PreparedMap: false,
                      Description: "Installed prepared runtime route." },
                    "Imported Content did not select the admitted route row.");
                Click("imported98-remove");
                Until("Imported Content confirms Remove on Restart", () =>
                    Get(window, "_importedStatus98")?.ToString()?.StartsWith("Route removal queued.", StringComparison.Ordinal) == true);
                Require(Hash(marker) == package && Hash(previous.Path) == previous.Digest,
                    "Queueing removal changed the live source folder or saved checkpoint.");
                Pass(step, new { package, assembly, checkpoint = previous.Digest });
                return WriteResult();
            }
            if (phase == "resume")''')
    path = output / "AuthoredDirectSceneWindow.cs"
    path.write_text(source, encoding="utf-8")
    return path


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("runtime", "stock", "fixture", "isolated", "output"):
        parser.add_argument(name, type=Path)
    parser.add_argument("mode", choices=("before", "after", "edit", "remove", "saved", "saved-ui", "resume"))
    parser.add_argument("extra", type=Path, nargs="?")
    args = parser.parse_args()
    runtime, stock, fixture, isolated, output = (
        path.resolve() for path in (args.runtime, args.stock, args.fixture, args.isolated, args.output))
    output.mkdir()
    state = isolated / "authored-state"
    package = fixture / "authored-state/UserData/editing/kuid-inbox/prepared-scenes/miniature-authored"
    if args.mode == "edit":
        isolated.mkdir()
        shutil.copyfile(fixture / "authored-source.json", isolated / "authored-source.json")
        shutil.copytree(package, state / "UserData/editing/kuid-inbox/chosen-folder")

    visible = args.mode in ("edit", "remove", "resume")
    source = window_source(output) if visible else HERE / "Build98PreparedSceneRootInboxProbe.cs"
    sdk = Path(os.environ["ProgramFiles"]) / "dotnet"
    dotnet = sdk / "dotnet.exe"
    csc = sdk / "sdk/8.0.412/Roslyn/bincore/csc.dll"
    reference = sdk / "packs/Microsoft.NETCore.App.Ref/8.0.18/ref/net8.0"
    references = [f"-reference:{path}" for root in (reference, runtime) for path in sorted(root.glob("*.dll"))]
    assembly = output / "probe.dll"
    (output / "candidate.json").write_text(json.dumps(dict(
        binarySha256=sha256((runtime / "TrainzLab.dll").read_bytes()).hexdigest(), source=str(source),
        sourceSha256=sha256(source.read_bytes()).hexdigest(), packageSha256=sha256((package / "scene.json").read_bytes()).hexdigest(),
        stock=str(stock), runtime=str(runtime), state=str(state), mode=args.mode), indent=2), encoding="utf-8")
    with (output / "build.log").open("wb") as log:
        subprocess.run([dotnet, csc, "-nologo", "-noconfig", "-target:exe", "-langversion:12.0", "-nullable:enable",
                        f"-out:{assembly}", *references, source], check=True, timeout=45, stdout=log, stderr=subprocess.STDOUT)
    env = dict(os.environ, PATH=f"{stock / 'runtimes/win-x64/native'}{os.pathsep}{os.environ['PATH']}",
               BUILD93_PAYLOAD=str(stock), B98_AUTHORED_MINIATURE_STOCK=str(stock / "TrainzResources"),
               B98_AUTHORED_MINIATURE_SOURCE=str(isolated), B98_AUTHORED_MINIATURE_PHASE=args.mode,
               B98_FUNCTIONAL_WINDOW_SLOT="center", TRAINZLAB_GAMEPLAY_BACKEND="csharp", ALSOFT_DRIVERS="null")
    run_args = [stock, output] if visible else [stock, package, state, output / "result.json", args.mode]
    if args.extra is not None:
        run_args.append(args.extra.resolve())
    with (output / "run.log").open("wb") as log:
        result = subprocess.run([dotnet, "exec", "--runtimeconfig", runtime / "TrainzLab.runtimeconfig.json",
                                 "--depsfile", runtime / "TrainzLab.deps.json", assembly, *run_args],
                                env=env, timeout=260, stdout=log, stderr=subprocess.STDOUT)
    if (output / "result.json").is_file():
        print((output / "result.json").read_text(encoding="utf-8"))
    else:
        print("\n".join((output / "run.log").read_text(encoding="utf-8", errors="replace").splitlines()[-24:]))
    return result.returncode


if __name__ == "__main__":
    raise SystemExit(main())
