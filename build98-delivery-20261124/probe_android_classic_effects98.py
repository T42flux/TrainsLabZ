"""Replay exact JPEG material and rigid-smoke CDPs through the generated Android picker offline."""

import argparse
import hashlib
import json
import os
from pathlib import Path

from probe_android_classic_general_cdp98 import ACTIVITY_TARGET, HERE, extract, load, one_replace, run, sha


CASES = (
    {"key": "50567:27008:1", "name": "MFM haybale", "type": "jpeg", "file": "0b713xi33931.cdp",
     "archiveSha256": "b455b93a97e4e5e5b2641e616ae57ea0926b4ab68e8a2db5ddde0d64f2af6845",
     "baselineGate": "Unsupported Classic ground image encoding: strings.jpg",
     "members": {"config.chump": "a44d1678eee0591a8a22d4aa0ebde16f648e466743815b4321d03342575a6e40",
                 "hay.jpg": "25bbd8a0ea60ac53270c4e044e6c0407dba808f702079e9edaeac2807608c99b",
                 "strings.jpg": "55d2c1bedd486538355d5a49984f77b382861f6cf5e96f3eef0af46945c7d217",
                 "strings2.jpg": "0432f741c0c3f624687e706f150b2142793780996f40df1f4b542a0ed91b607d"}},
    {"key": "351022:25014:1", "name": "WS Kamin", "type": "smoke", "file": "6w1glp4f2596.cdp",
     "archiveSha256": "7c7b374b520cc1bfa3b104c0f6ae71af4729e1edc9c19dfa38b512504e1dc71c",
     "baselineGate": "Classic IM bau.im: Invalid signal lamp attachment name termination.",
     "members": {"config.chump": "ead8d7d8e919b558b940b99552b5af4ce726e4a63beae5d9cff006517385d880",
                 "bau.im": "d447756a826be1214a059b1415422434674071f03be746d699852a67589153f8"}},
)


def run_revision(prepared, runtime, stock, plan, output, baseline):
    manifest_path = prepared / "source-manifest.json"
    manifest = json.loads(load(manifest_path))
    manifest_sha = sha(manifest_path)
    if json.loads(load(prepared / "prepare-receipt.json"))["sourceManifestSha256"] != manifest_sha:
        raise ValueError("Android preparation receipt does not seal the source manifest")
    activity = prepared / "files/src/Game" / ACTIVITY_TARGET
    (row,) = (source for source in manifest["sources"] if source["target"] == ACTIVITY_TARGET)
    dll_sha, activity_sha = sha(runtime / "TrainzLab.dll"), sha(activity)
    if manifest["desktopDllSha256"] != dll_sha or row["sha256"] != activity_sha:
        raise ValueError("Prepared Activity and runtime differ from the source manifest")
    activity_text = load(activity)
    dispatch = extract(activity_text, "    private void CopyPreparedKuidFolder98(", "    private void ShowLocalKuidPickerFailure98(").rstrip()
    if dispatch.count("ClassicSourceImports98.TryQueue(") != 1 or activity_text.count(
            "AssetLoader.ApplyAndroidLocalContentAtStartup98(runtimeAssets, userData)") != 1:
        raise ValueError("Classic picker or Android startup dispatch changed")

    adapter_source = HERE / "Build98AndroidClassicSafProbe.cs"
    adapter_text = load(adapter_source)
    adapter = one_replace(extract(adapter_text, "    private sealed record AppDirectory(", "\n}\n\nnamespace Android.Net"),
                          "        // GENERATED_SAF_METHODS", dispatch)
    template = HERE / "Build98AndroidClassicEffectsCdpProbe.cs"
    probe = one_replace(load(template), "    // GENERATED_PROVIDER_ADAPTER", adapter)
    probe += "\n" + adapter_text[adapter_text.index("namespace Android.Net"):]

    output.mkdir()
    generated = output / "Build98AndroidClassicEffectsCdpProbe.generated.cs"
    generated.write_text(probe, encoding="utf-8", newline="\n")
    pins = {"activitySha256": activity_sha, "dispatchSha256": hashlib.sha256(dispatch.encode()).hexdigest(),
            "gameAssemblySha256": dll_sha, "manifestSha256": manifest_sha, "planSha256": sha(plan),
            "generatedProbeSha256": sha(generated), "templateSha256": sha(template),
            "adapterTemplateSha256": sha(adapter_source), "sharedRuntime": str(runtime), "stock": str(stock)}
    (output / "pins.json").write_text(json.dumps(pins, indent=2) + "\n", encoding="utf-8")

    dotnet_root = Path(os.environ["ProgramFiles"]) / "dotnet"
    dotnet = dotnet_root / "dotnet.exe"
    compiler = dotnet_root / "sdk/8.0.412/Roslyn/bincore/csc.dll"
    reference = dotnet_root / "packs/Microsoft.NETCore.App.Ref/8.0.18/ref/net8.0"
    runner = output / "android-classic-effects-cdp-probe.dll"
    env = dict(os.environ, BUILD93_PAYLOAD=str(stock.parent), ALSOFT_DRIVERS="null")
    references = sorted(reference.glob("*.dll")) + [runtime / name for name in ("TrainzLab.dll", "OpenTK.Mathematics.dll")]
    compiler_args = [dotnet, compiler, "-nologo", "-noconfig", "-target:exe", "-langversion:12.0", f"-out:{runner}"]
    if run([*compiler_args, *(f"-reference:{ref}" for ref in references), generated], output / "compile.log", env, 45):
        raise RuntimeError("Offline probe failed to compile")
    command = [dotnet, "exec", "--runtimeconfig", runtime / "TrainzLab.runtimeconfig.json", "--depsfile",
               runtime / "TrainzLab.deps.json", runner, stock, plan, output]
    phases = [("run", "result.json", ["--baseline"])] if baseline else [
        ("run", "result.json", []), ("cold", "cold-result.json", ["--cold"])]
    for log, result, extra in phases:
        if run([*command, *extra], output / f"{log}.log", env, 60):
            raise RuntimeError(f"Offline Android {log} failed")
        if json.loads(load(output / result))["gameAssemblySha256"] != dll_sha:
            raise ValueError(f"Offline Android {log} loaded an unrelated game assembly")


def check_haybale_pixels(candidate):
    from PIL import Image

    local = candidate / "50567-27008-1/UserData/local"
    descriptor = json.loads(load(local / "converted/50567-27008-1/asset.json"))
    (original,) = local.rglob("hay.jpg")
    mappings = {
        "*haybale*11594FBE*hay3*m.onetex": ("strings.jpg", True, (128, 64)),
        "*haybale*62624E4A*material #4*m.onetex": ("strings2.jpg", True, (64, 64)),
        "*haybale*7E118E8D*hay2*m.onetex": ("hay.jpg", False, (128, 64)),
    }
    if {row["name"] for row in descriptor["materials"]} != mappings.keys():
        raise ValueError("Installed material names differ")
    rows = []
    for row in descriptor["materials"]:
        filename, alpha_from_gray, size = mappings[row["name"]]
        source = original.with_name(filename)
        texture = local / "textures" / Path(row["texture"]).name
        with Image.open(source) as jpg, Image.open(texture) as png:
            if jpg.format != "JPEG" or png.format != "PNG" or jpg.size != size or png.size != size:
                raise ValueError(f"Image formats or extent differ for {filename}")
            rgb_original = jpg.convert("RGB")
            rgba_prepared = png.convert("RGBA")
            rgb_delta = max(abs(a - b) for a, b in zip(rgb_original.tobytes(), rgba_prepared.convert("RGB").tobytes()))
            alpha = rgba_prepared.getchannel("A")
            if rgb_delta > 2 or (alpha_from_gray and alpha.tobytes() != rgb_original.convert("L").tobytes()) or (
                    not alpha_from_gray and alpha.getextrema() != (255, 255)):
                raise ValueError(f"Original JPEG material pixels or alpha differ for {filename}")
        rows.append({"source": filename, "size": size, "jpegSha256": sha(source), "preparedPngSha256": sha(texture),
                     "maximumRgbDelta": rgb_delta, "exactAlpha": "source luminance" if alpha_from_gray else "opaque"})
    return rows


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("prepared", type=Path)
    parser.add_argument("runtime", type=Path)
    parser.add_argument("stock", type=Path)
    parser.add_argument("download_cache", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--baseline", nargs=2, type=Path, metavar=("PREPARED", "RUNTIME"))
    parser.add_argument("--jpeg-pixels", action="store_true", help="Compare installed textures to a separate Pillow decode")
    args = parser.parse_args()
    output = args.output.resolve()
    output.mkdir(parents=True)
    fixtures = [dict(case, archive=str((args.download_cache / case["file"]).resolve(strict=True))) for case in CASES]
    plan = output / "source-plan.json"
    plan.write_text(json.dumps(fixtures, indent=2) + "\n", encoding="utf-8")
    if args.baseline:
        prepared, runtime = (path.resolve(strict=True) for path in args.baseline)
        run_revision(prepared, runtime, args.stock.resolve(strict=True), plan, output / "baseline", baseline=True)
    run_revision(args.prepared.resolve(strict=True), args.runtime.resolve(strict=True), args.stock.resolve(strict=True),
                 plan, output / "candidate", baseline=False)
    if args.jpeg_pixels:
        rows = check_haybale_pixels(output / "candidate")
        (output / "jpeg-pixels.json").write_text(json.dumps(rows, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
