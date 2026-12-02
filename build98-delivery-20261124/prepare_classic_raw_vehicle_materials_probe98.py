"""Copy numbered raw source owners and apply a guarded vehicle supplier in isolation."""

import argparse
import json
from pathlib import Path
import runpy
import shutil


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("output", type=Path)
    scripts = Path(__file__).resolve().parent
    parser.add_argument("--supplier", type=Path, default=scripts / "classic_source_vehicle_materials98.py")
    parser.add_argument("--probe", type=Path, default=scripts / "Build98ClassicRawVehicleMaterialsProbe.cs")
    parser.add_argument("--guard-only", action="append", default=[],
                        help="Check supplier edits in this file and use its unchanged compiled implementation.")
    parser.add_argument("--compile-record", action="append", default=[],
                        help="Compile the prepared audio reader, using the existing runtime AudioEngine partial.")
    args = parser.parse_args()
    args.output.mkdir()
    files = {p.name: p.read_text(encoding="utf-8-sig") for p in args.source.glob("ClassicSource*.cs")}
    if (args.source / "TracksideWorldName98.cs").is_file():
        files["TracksideWorldName98.cs"] = (args.source / "TracksideWorldName98.cs").read_text(encoding="utf-8-sig")
    for name in ("ClassicStaticIm98.cs", "ClassicStaticScenery98.cs", "ClassicSceneryLighting98.cs",
                 "PreparedPassiveEngine98.cs", "ClassicCdpHuffman98.cs", *args.guard_only, *args.compile_record):
        source = args.source / name
        if name in args.guard_only and not source.is_file():
            manifest = json.loads((args.source.parents[3] / "sources.json").read_text(encoding="utf-8-sig"))
            source, = (Path(row["source"]) for row in manifest["sources"] if Path(row["logical"]).name == name)
        files[name] = source.read_text(encoding="utf-8-sig")

    def edit(name, before, after):
        if files[name].count(before) != 1:
            raise ValueError(f"Guard mismatch: {name}")
        files[name] = files[name].replace(before, after)

    def add(name):
        files[name] = (scripts / name).read_text(encoding="utf-8-sig")

    runpy.run_path(args.supplier, init_globals={"add": add, "edit": edit})
    types = (args.source / "LocalKuidConsists98.cs").read_text(encoding="utf-8-sig")
    files["ConsistTypes.cs"] = types.split("public static partial class AssetLoader", 1)[0]
    # Binary-consist conversion is out of scope. The duplicate internal type
    # would otherwise cross the runtime/isolated assembly boundary.
    edit("ClassicSourceConsists98.cs", "return AssetLoader.DecodeLocalConsistSource98(bytes, config);",
         'throw new InvalidOperationException("The isolated wagon probe does not decode binary consists.");')
    for name in args.compile_record:
        files[name] = files[name].split("public sealed partial class AudioEngine", 1)[0]
    for name, source in files.items():
        if name not in args.guard_only:
            (args.output / name).write_text(source, encoding="utf-8")
    shutil.copyfile(args.probe, args.output / "Probe.cs")


if __name__ == "__main__":
    main()
