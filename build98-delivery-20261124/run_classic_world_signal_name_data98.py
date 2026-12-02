"""Run the original-byte, config and anchored glyph oracle against a numbered or isolated build."""
import argparse
import os
from pathlib import Path
import runpy
import subprocess


HERE = Path(__file__).resolve().parent


def scoped_sources(folder, output):
    source = folder / "src/Game/Build98"
    covered = {name: (source / name).read_text(encoding="utf-8-sig") for name in
               ("ClassicSourceSignalLabels98.cs", "ClassicSourceTrackside98.cs", "ClassicSceneryLighting98.cs")}

    def edit(name, before, after):
        if name in covered:
            if covered[name].count(before) != 1:
                raise ValueError(f"Source guard failed for {name}")
            covered[name] = covered[name].replace(before, after)

    runpy.run_path(HERE / "classic_anchored_world_signal_names98.py", init_globals={"edit": edit, "add": lambda _: None})
    lighting = "ClassicSceneryLighting98.cs"
    covered[lighting] = covered[lighting].split("    internal static Dictionary<int, ClassicSceneryLighting98> ReadRows(", 1)[0] + "}\n"
    covered["GlobalUsings.cs"] = "\n".join(f"global using System{x};" for x in ("", ".Collections.Generic", ".IO", ".Linq", ".Threading"))
    for name, content in covered.items():
        (output / name).write_text(content, encoding="utf-8")
    names = ("ClassicSourceGroundTextures98.cs", "ClassicSourceGroundTextureInput98.cs", "ClassicSourceGroundBmp98.cs",
             "ClassicSourceBakedTexture98.cs", "ClassicCdpHuffman98.cs", "ClassicStaticScenery98.cs",
             "ClassicStaticIm98.cs", "ClassicSourceSceneryMaterials98.cs", "ClassicSourceVehicleMaterials98.cs")
    return [*(output / name for name in covered), *(source / name for name in names), HERE / "TracksideWorldName98.cs"]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("runtime", type=Path)
    parser.add_argument("fixture", type=Path)
    parser.add_argument("output", type=Path)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--baseline", action="store_true")
    mode.add_argument("--isolated-source", type=Path)
    args = parser.parse_args()
    runtime, fixture, output = (path.resolve() for path in (args.runtime, args.fixture, args.output))
    output.mkdir()
    dotnet = Path(os.environ["ProgramFiles"]) / "dotnet/dotnet.exe"
    compiler = dotnet.parent / "sdk/8.0.412/Roslyn/bincore/csc.dll"
    sdk = dotnet.parent / "packs/Microsoft.NETCore.App.Ref/8.0.18/ref/net8.0"
    refs = [f"-reference:{path}" for folder in (sdk, runtime) for path in sorted(folder.glob("*.dll"))]
    sources = scoped_sources(args.isolated_source.resolve(), output) if args.isolated_source else []
    probe = output / "probe.dll"
    with (output / "compile.log").open("wb") as log:
        code = subprocess.run([dotnet, compiler, "-nologo", "-noconfig", "-target:exe", "-langversion:12", "-nullable:enable",
                               "-define:CLASSIC_GROUND_STANDALONE_PROBE", f"-out:{probe}", *refs, *sources,
                               HERE / "Build98ClassicWorldSignalNameData.cs"], stdout=log, stderr=subprocess.STDOUT, timeout=45).returncode
    if code:
        error = (output / "compile.log").read_text(encoding="utf-8", errors="replace")
        print("\n".join(line for line in error.splitlines() if "error " in line))
        return code
    with (output / "run.log").open("wb") as log:
        code = subprocess.run([dotnet, "exec", "--runtimeconfig", runtime / "TrainzLab.runtimeconfig.json", "--depsfile",
                               runtime / "TrainzLab.deps.json", probe, fixture, output / "result.json",
                               *(["baseline"] if args.baseline else [])], stdout=log, stderr=subprocess.STDOUT, timeout=45).returncode
    print((output / "run.log").read_text(encoding="utf-8", errors="replace"))
    return code


if __name__ == "__main__":
    raise SystemExit(main())
