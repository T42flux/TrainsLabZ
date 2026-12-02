"""Run authored label controls and replay original source metadata on the checked converter."""
import argparse
import json
import os
from pathlib import Path
import runpy
import subprocess

from audit_classic_trackside_metadata98 import replay


HERE = Path(__file__).resolve().parent


def private_sources(folder, output):
    source = folder / "src/Game/Build98"
    raw = "ClassicSourceTrackside98.cs"
    content = (source / raw).read_text(encoding="utf-8-sig")

    def edit(name, previous, updated):
        nonlocal content
        if name != raw or content.count(previous) != 1:
            raise ValueError(f"Private source guard failed for {name}")
        content = content.replace(previous, updated)

    runpy.run_path(HERE / "classic_signal_legacy_font_metadata98.py", init_globals=dict(edit=edit, add=lambda _: None))
    prepared = output / raw
    prepared.write_text(content, encoding="utf-8")
    lighting = output / "ClassicSceneryLighting98.cs"
    light_source = (source / lighting.name).read_text(encoding="utf-8-sig")
    # Renderer-side receiver uses internal game materials; retain the original converter-side value type and methods.
    lighting.write_text(light_source.split("    internal static Dictionary<int, ClassicSceneryLighting98> ReadRows(", 1)[0] + "}\n", encoding="utf-8")
    implicit = output / "GlobalUsings.cs"
    implicit.write_text("\n".join(f"global using System{x};" for x in
                        ("", ".Collections.Generic", ".IO", ".Linq", ".Threading")) + "\n", encoding="utf-8")
    return [prepared, lighting, implicit, HERE / "ClassicSourceSignalLabels98.cs"] + [source / name for name in (
        "ClassicSourceGroundTextures98.cs", "ClassicSourceGroundTextureInput98.cs", "ClassicSourceGroundBmp98.cs",
        "ClassicSourceBakedTexture98.cs", "ClassicCdpHuffman98.cs", "ClassicStaticScenery98.cs",
        "ClassicStaticIm98.cs", "ClassicSourceSceneryMaterials98.cs")]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("runtime", type=Path)
    parser.add_argument("fixture", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--isolated-source", type=Path)
    parser.add_argument("--baseline", action="store_true")
    args = parser.parse_args()
    if args.baseline and args.isolated_source:
        parser.error("The baseline runs the unmodified numbered runtime.")
    runtime, fixture, output = (path.resolve() for path in (args.runtime, args.fixture, args.output))
    output.mkdir()
    dotnet = Path(os.environ["ProgramFiles"]) / "dotnet/dotnet.exe"
    compiler = dotnet.parent / "sdk/8.0.412/Roslyn/bincore/csc.dll"
    sdk = dotnet.parent / "packs/Microsoft.NETCore.App.Ref/8.0.18/ref/net8.0"
    refs = [f"-reference:{path}" for folder in (sdk, runtime) for path in sorted(folder.glob("*.dll"))]
    sources = private_sources(args.isolated_source.resolve(), output) if args.isolated_source else []

    def compile_probe(name, probe):
        build = output / (name + ".dll")
        with (output / (name + "-compile.log")).open("wb") as log:
            result = subprocess.run([dotnet, compiler, "-nologo", "-noconfig", "-target:exe", "-langversion:12",
                                    "-nullable:enable", "-define:CLASSIC_GROUND_STANDALONE_PROBE",
                                    f"-out:{build}", *refs, *sources, probe],
                                    stdout=log, stderr=subprocess.STDOUT, timeout=45)
        if result.returncode:
            raise RuntimeError((output / (name + "-compile.log")).read_text(encoding="utf-8", errors="replace")[-3000:])
        return build

    probe = compile_probe("plate", HERE / "Build98ClassicSignalFontMetadataProbe.cs")
    with (output / "plate-run.log").open("wb") as log:
        result = subprocess.run([dotnet, "exec", "--runtimeconfig", runtime / "TrainzLab.runtimeconfig.json",
                                 "--depsfile", runtime / "TrainzLab.deps.json", probe, fixture, output,
                                 *(["baseline"] if args.baseline else [])],
                                stdout=log, stderr=subprocess.STDOUT, timeout=45)
    print((output / "plate-run.log").read_text(encoding="utf-8", errors="replace"))
    if result.returncode:
        return result.returncode
    metadata = (HERE / "Build98ClassicTracksideMetadataProbe.cs").read_text(encoding="utf-8-sig")
    source = output / "Build98ClassicTracksideMetadataProbe.cs"
    if sources:
        metadata = metadata.replace("typeof(AssetLoader).Assembly.GetType(", "Assembly.GetExecutingAssembly().GetType(")
    source.write_text(metadata, encoding="utf-8")
    census_probe = compile_probe("metadata", source)
    roots = [Path(value) for value in json.loads((HERE / "r718-classic-ground-material-builds.json").read_bytes())["roots"]]
    report = replay(roots, census_probe, runtime)
    (output / "metadata.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(report["kinds"]["mosignal"], indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
