"""Exercise generated Activity import methods with a nonseekable SAF host adapter."""

import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("activity", type=Path)
    parser.add_argument("desktop_runtime", type=Path)
    parser.add_argument("fixture", type=Path)
    parser.add_argument("out", type=Path)
    parser.add_argument("--envelopes", type=Path)
    parser.add_argument("--ground-fixture", type=Path)
    parser.add_argument("--mixed-fixture", type=Path)
    parser.add_argument("--stock", type=Path)
    parser.add_argument("--scenery-fixture", type=Path)
    parser.add_argument("--scenery-baseline", action="store_true")
    parser.add_argument("--baked-fixture", type=Path)
    parser.add_argument("--baked-transports", type=Path)
    parser.add_argument("--baked-baseline", action="store_true")
    args = parser.parse_args()
    ground_inputs = (args.ground_fixture, args.mixed_fixture)
    if any(ground_inputs) and not (all(ground_inputs) and args.stock):
        parser.error("Ground restart checks need --ground-fixture, --mixed-fixture and --stock together.")
    if args.scenery_baseline and not args.scenery_fixture:
        parser.error("--scenery-baseline requires --scenery-fixture.")
    if args.scenery_fixture and not args.stock:
        parser.error("Scenery restart checks require --stock.")
    if any((args.baked_fixture, args.baked_transports, args.baked_baseline)) and not all(
            (args.baked_fixture, args.baked_transports, args.stock)):
        parser.error("Baked checks need --baked-fixture, --baked-transports and --stock.")
    source_out = args.out.with_name(args.out.name + "-source")
    if args.out.exists() or source_out.exists():
        parser.error("Use a fresh output directory.")

    delivery = Path(__file__).resolve().parent
    runner = delivery.parent / "TrainsLabZ/tools/migration/run_fast_check83.py"
    template = delivery / "Build98AndroidClassicSafProbe.cs"
    activity = args.activity.read_text(encoding="utf-8-sig")
    begin = "    private void CopyPreparedKuidFolder98("
    end = "    private void ShowLocalKuidPickerFailure98("
    marker = "        // GENERATED_SAF_METHODS"
    probe = template.read_text(encoding="utf-8-sig")
    if activity.count(begin) != 1 or activity.count(end) != 1 or probe.count(marker) != 1:
        raise ValueError("Android Activity probe boundaries differ.")
    dispatch = activity[activity.index(begin):activity.index(end)].rstrip()
    unified = "ClassicSourceImports98.TryQueue(" in dispatch
    calls = ("ClassicSourceImports98.TryQueue(", "ClassicSourceImports98.QueueFolder(") if unified else (
        "ClassicSourceConsists98.TryQueue(", "ClassicSourceConsists98.QueueConfigs(")
    for call in calls:
        if dispatch.count(call) != 1:
            raise ValueError(f"Generated Activity lost {call}.")
    if (args.ground_fixture or args.scenery_fixture or args.baked_fixture) and (not unified or
            activity.count("AssetLoader.ApplyAndroidLocalContentAtStartup98(runtimeAssets, userData)") != 1):
        raise ValueError("Classic source checks require the generated unified picker and its Android startup owner.")

    source_out.mkdir(parents=True)
    source = source_out / "Build98AndroidClassicSafProbe.generated.cs"
    baked_probe = (delivery / "Build98ClassicBakedIntakeProbe.cs").read_text(encoding="utf-8-sig")
    source.write_text(probe.replace(marker, dispatch) + "\n" + baked_probe, encoding="utf-8")
    receipt = {
        "generatedActivity": str(args.activity.resolve()),
        "generatedActivitySha256": hashlib.sha256(args.activity.read_bytes()).hexdigest(),
        "extractedDispatchSha256": hashlib.sha256(dispatch.encode()).hexdigest(),
        "desktopRuntime": str(args.desktop_runtime.resolve()),
        "desktopDllSha256": hashlib.sha256((args.desktop_runtime / "TrainzLab.dll").read_bytes()).hexdigest(),
        "fixture": str(args.fixture.resolve()),
    }
    env = dict(os.environ, B98_ANDROID_CLASSIC_SAF_FIXTURE=str(args.fixture.resolve()))
    if args.envelopes:
        env["B98_ANDROID_CLASSIC_SAF_ENVELOPES"] = str(args.envelopes.resolve())
        receipt["envelopeFixtures"] = env["B98_ANDROID_CLASSIC_SAF_ENVELOPES"]
    if args.stock:
        env["B98_ANDROID_CLASSIC_SAF_STOCK"] = str(args.stock.resolve())
        receipt["stock"] = env["B98_ANDROID_CLASSIC_SAF_STOCK"]
    if args.scenery_fixture:
        env["B98_ANDROID_CLASSIC_SCENERY_FIXTURE"] = str(args.scenery_fixture.resolve())
        env["B98_ANDROID_CLASSIC_SCENERY_BASELINE"] = str(int(args.scenery_baseline))
        receipt.update(sceneryFixture=env["B98_ANDROID_CLASSIC_SCENERY_FIXTURE"],
                       sceneryBaseline=args.scenery_baseline,
                       sceneryOracleSha256=hashlib.sha256((args.scenery_fixture / "fixture.json").read_bytes()).hexdigest())
    if args.ground_fixture:
        env["B98_ANDROID_CLASSIC_GROUND_FIXTURE"] = str(args.ground_fixture.resolve())
        env["B98_ANDROID_CLASSIC_MIXED_FIXTURE"] = str(args.mixed_fixture.resolve())
        receipt.update(groundFixture=env["B98_ANDROID_CLASSIC_GROUND_FIXTURE"],
                       mixedFixture=env["B98_ANDROID_CLASSIC_MIXED_FIXTURE"])
    if args.baked_fixture:
        env["B98_CLASSIC_BAKED_FIXTURE"] = str(args.baked_fixture.resolve())
        env["B98_CLASSIC_BAKED_TRANSPORT"] = str(args.baked_transports.resolve())
        env["B98_CLASSIC_BAKED_BASELINE"] = str(int(args.baked_baseline))
        receipt.update(bakedFixture=env["B98_CLASSIC_BAKED_FIXTURE"], bakedTransports=env["B98_CLASSIC_BAKED_TRANSPORT"],
                       bakedBaseline=args.baked_baseline,
                       bakedOracleSha256=hashlib.sha256((args.baked_fixture / "fixture.json").read_bytes()).hexdigest(),
                       bakedDocumentSha256={name: hashlib.sha256((args.baked_transports / name).read_bytes()).hexdigest()
                                            for name in ("mixed.cdp2", "mixed-damaged.cdp2")})
    (source_out / "generated-methods.json").write_text(json.dumps(receipt, indent=2) + "\n", encoding="utf-8")
    command = [sys.executable, "-B", str(runner), "--source", str(source),
               "--candidate", str(args.desktop_runtime), "--out", str(args.out)]
    return subprocess.run(command, env=env, timeout=120).returncode


if __name__ == "__main__":
    raise SystemExit(main())
