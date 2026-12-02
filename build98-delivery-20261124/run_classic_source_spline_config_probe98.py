"""Build and run the bounded Classic spline conversion probe against a numbered DLL."""

import argparse
import os
from pathlib import Path
import runpy
import subprocess


HERE = Path(__file__).resolve().parent


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("runtime", type=Path)
    parser.add_argument("fixture", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--isolated-source", type=Path)
    parser.add_argument("--chunky", action="store_true")
    args = parser.parse_args()
    runtime, fixture, output = (path.resolve() for path in (args.runtime, args.fixture, args.output))
    output.mkdir()
    dotnet_root = Path(os.environ["ProgramFiles"]) / "dotnet"
    dotnet = dotnet_root / "dotnet.exe"
    compiler = dotnet_root / "sdk/8.0.412/Roslyn/bincore/csc.dll"
    sdk_refs = dotnet_root / "packs/Microsoft.NETCore.App.Ref/8.0.18/ref/net8.0"
    references = [f"-reference:{path}" for root in (sdk_refs, runtime) for path in sorted(root.glob("*.dll"))]
    sources = [HERE / ("Build98ClassicChunkyTrackProbe.cs" if args.chunky else "Build98ClassicSourceSplineConfigProbe.cs")]
    if args.isolated_source is not None:
        source_root = args.isolated_source.resolve() / "src/Game/Build98"
        geometry = HERE / "classic-spline-geometry-probe-compile"
        if args.chunky:
            sources += prepare_scoped_chunky_sources(source_root, output)
        else:
            sources += [HERE / "classic-spline-config-isolated/IsolatedOwner.cs", HERE / "ClassicSourceSplines98.cs"]
        sources += [source_root / file for file in ("ClassicSourceGroundTextures98.cs",
            "ClassicSourceGroundTextureInput98.cs", "ClassicSourceGroundBmp98.cs", "ClassicSourceBakedTexture98.cs",
            "ClassicCdpHuffman98.cs")]
        sources += [geometry / file for file in ("ClassicStaticIm98.cs", "ClassicSourceSceneryMaterials98.cs",
            "LightingSourceTerms.cs", "ClassicSourceSplineGeometry98.cs")]
    probe = output / "probe.dll"
    with (output / "compile.log").open("wb") as log:
        compile_result = subprocess.run([
            dotnet, compiler, "-nologo", "-noconfig", "-target:exe", "-langversion:12.0",
            "-nullable:enable", f"-out:{probe}", *references, *sources,
        ], stdout=log, stderr=subprocess.STDOUT, timeout=45)
    if compile_result.returncode != 0:
        print((output / "compile.log").read_text(encoding="utf-8", errors="replace"))
        return compile_result.returncode
    with (output / "run.log").open("wb") as log:
        run = subprocess.run([
            dotnet, "exec", "--runtimeconfig", runtime / "TrainzLab.runtimeconfig.json",
            "--depsfile", runtime / "TrainzLab.deps.json", probe, fixture, output,
        ], stdout=log, stderr=subprocess.STDOUT, timeout=45)
    print("\n".join((output / "run.log").read_text(encoding="utf-8", errors="replace").splitlines()[-8:]))
    return run.returncode


def prepare_scoped_chunky_sources(source_root, output):
    raw = "ClassicSourceSplines98.cs"
    changed = {raw: (source_root / raw).read_text(encoding="utf-8-sig")}

    def edit(name, old, new):
        if name == raw:
            if changed[name].count(old) != 1:
                raise ValueError(f"Scoped ChunkyTrack compile guard failed: {name}: {old!r}")
            changed[name] = changed[name].replace(old, new)

    runpy.run_path(HERE / "classic_source_chunky_track98.py", init_globals=dict(edit=edit, add=lambda _: None))
    target = output / raw
    target.write_text(changed[raw], encoding="utf-8")
    bridge = output / "RuntimeBridge.cs"
    bridge.write_text("""global using System;
global using System.IO;
global using System.Linq;
global using System.Collections.Generic;
global using System.Threading;
using System.Reflection;
namespace TrainzLab.Assets;
internal static class UserSessionRegistry93
{
    internal static void NoLinks(string path)
    {
        var owner = typeof(AssetLoader).Assembly.GetType("TrainzLab.Engine.UserSessionRegistry93", true)!;
        owner.GetMethod("NoLinks", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, new object[] { path });
    }
}
""", encoding="utf-8")
    return [target, HERE / "ClassicSourceChunkyTrack98.cs", bridge]


if __name__ == "__main__":
    raise SystemExit(main())
