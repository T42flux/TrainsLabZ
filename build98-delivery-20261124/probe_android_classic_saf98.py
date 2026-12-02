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
    parser.add_argument("--cross-intake-fixture", type=Path)
    parser.add_argument("--cross-intake-baseline", action="store_true")
    parser.add_argument("--integer-owner-fixture", type=Path)
    parser.add_argument("--trackside-compat-fixture", type=Path)
    parser.add_argument("--text-consist-fixture", type=Path)
    parser.add_argument("--passive-wagon-fixture", type=Path)
    parser.add_argument("--board-font-fixtures", type=Path, nargs=3, metavar=("BOARDS", "FONTS", "MIXED"))
    parser.add_argument("--route-pair-fixture", type=Path, nargs=2, metavar=("FIXTURE", "STATE"))
    parser.add_argument("--route-archive-baseline", action="store_true")
    parser.add_argument("--route-cache-refusals", action="store_true")
    parser.add_argument("--powered-signal-route-plan", type=Path)
    parser.add_argument("--timeout-seconds", type=int, default=120)
    args = parser.parse_args()
    if args.timeout_seconds <= 0:
        parser.error("--timeout-seconds must be positive.")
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
    if (args.cross_intake_fixture or args.cross_intake_baseline) and not (args.cross_intake_fixture and args.stock):
        parser.error("Cross-category checks need --cross-intake-fixture and --stock.")
    if args.integer_owner_fixture and not args.stock:
        parser.error("Integer Owner checks need --stock.")
    if (args.trackside_compat_fixture or args.text_consist_fixture or args.passive_wagon_fixture or args.board_font_fixtures) and not args.stock:
        parser.error("Trackside compatibility, text consist and passive wagon checks need --stock.")
    if args.route_cache_refusals and args.route_archive_baseline:
        parser.error("Cached folder and archive checks require both scene transports.")
    if (args.route_pair_fixture or args.route_archive_baseline or args.route_cache_refusals) and not (args.route_pair_fixture and args.stock):
        parser.error("Route pair checks need --route-pair-fixture and --stock.")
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
    if any((args.ground_fixture, args.scenery_fixture, args.baked_fixture, args.cross_intake_fixture,
            args.integer_owner_fixture, args.trackside_compat_fixture, args.text_consist_fixture,
            args.passive_wagon_fixture, args.board_font_fixtures, args.powered_signal_route_plan)) and (not unified or
            activity.count("AssetLoader.ApplyAndroidLocalContentAtStartup98(runtimeAssets, userData)") != 1):
        raise ValueError("Classic source checks require the generated unified picker and its Android startup owner.")

    if args.powered_signal_route_plan and not args.stock:
        parser.error("The powered vehicle, signal and populated route checks need --stock.")
    if args.route_pair_fixture or args.powered_signal_route_plan:
        has_archive = dispatch.count("PreparedRuntimeScenes98.TryQueueArchive(") == 1
        if has_archive == args.route_archive_baseline or dispatch.count("PreparedRuntimeScenes98.TryQueueFolder(") != 1:
            raise ValueError("Generated Activity prepared scene folder/archive dispatch differs from the expected lifecycle.")
        resolve = "PreparedRuntimeScenes98.Resolve(deployment.AssetRoot, userData)"
        apply = "ApplyAndroidLocalContentAtStartup98(runtimeAssets, userData)"
        if activity.count(resolve) != 1 or activity.count(apply) != 1 or activity.index(resolve) >= activity.index(apply):
            raise ValueError("Generated Activity prepared scene startup order differs.")

    source_out.mkdir(parents=True)
    source = source_out / "Build98AndroidClassicSafProbe.generated.cs"
    baked_probe = (delivery / "Build98ClassicBakedIntakeProbe.cs").read_text(encoding="utf-8-sig")
    cross_probe = (delivery / "Build98ClassicSplineTracksideIntakeProbe.cs").read_text(encoding="utf-8-sig")
    wagon_probe = (delivery / "Build98ClassicPassiveWagonSafProbe.cs").read_text(encoding="utf-8-sig")
    board_font_probe = (delivery / "Build98ClassicBoardFontSafProbe.cs").read_text(encoding="utf-8-sig")
    route_probe = (delivery / "Build98ClassicRoutePairSafProbe.cs").read_text(encoding="utf-8-sig")
    powered_signal_route = (delivery / "Build98ClassicPoweredSignalRouteSafProbe.cs").read_text(encoding="utf-8-sig")
    audio_bogie = (delivery / "Build98ClassicAudioBogieSafProbe.cs").read_text(encoding="utf-8-sig")
    source.write_text("\n".join((probe.replace(marker, dispatch), baked_probe, cross_probe, wagon_probe,
                                 board_font_probe, route_probe, powered_signal_route, audio_bogie)),
                      encoding="utf-8")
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
    if args.cross_intake_fixture:
        env["B98_CLASSIC_CROSS_INTAKE_FIXTURE"] = str(args.cross_intake_fixture.resolve())
        env["B98_CLASSIC_CROSS_INTAKE_BASELINE"] = str(int(args.cross_intake_baseline))
        receipt.update(crossIntakeFixture=env["B98_CLASSIC_CROSS_INTAKE_FIXTURE"],
                       crossIntakeBaseline=args.cross_intake_baseline,
                       crossIntakeOracleSha256=hashlib.sha256((args.cross_intake_fixture / "fixture.json").read_bytes()).hexdigest())
    if args.integer_owner_fixture:
        env["B98_CLASSIC_INTEGER_OWNER_FIXTURE"] = str(args.integer_owner_fixture.resolve())
        receipt.update(integerOwnerFixture=env["B98_CLASSIC_INTEGER_OWNER_FIXTURE"],
                       integerOwnerSha256={name: hashlib.sha256((args.integer_owner_fixture / name).read_bytes()).hexdigest()
                                           for name in ("config-hashes.json", "integer.cdp2", "conflict.cdp2")})
    if args.trackside_compat_fixture:
        env["B98_CLASSIC_TRACKSIDE_COMPAT_FIXTURE"] = str(args.trackside_compat_fixture.resolve())
        receipt.update(tracksideCompatibilityFixture=env["B98_CLASSIC_TRACKSIDE_COMPAT_FIXTURE"],
                       tracksideCompatibilitySha256={
                           path.relative_to(args.trackside_compat_fixture).as_posix(): hashlib.sha256(path.read_bytes()).hexdigest()
                           for path in sorted(args.trackside_compat_fixture.rglob("*"))
                           if path.is_file()})
    if args.text_consist_fixture:
        env["B98_CLASSIC_TEXT_CONSIST_FIXTURE"] = str(args.text_consist_fixture.resolve())
        receipt.update(textConsistFixture=env["B98_CLASSIC_TEXT_CONSIST_FIXTURE"],
                       textConsistSourceSha256={
                           name: hashlib.sha256((args.text_consist_fixture / name).read_bytes()).hexdigest()
                           for name in ("formation/config.txt", "formation/art/plate.png")})
    if args.passive_wagon_fixture:
        env["B98_CLASSIC_PASSIVE_WAGON_FIXTURE"] = str(args.passive_wagon_fixture.resolve())
        receipt.update(passiveWagonFixture=env["B98_CLASSIC_PASSIVE_WAGON_FIXTURE"],
                       passiveWagonFixtureSha256=hashlib.sha256((args.passive_wagon_fixture / "fixture.json").read_bytes()).hexdigest())
    if args.board_font_fixtures:
        boards, fonts, mixed = (str(path.resolve()) for path in args.board_font_fixtures)
        env.update(B98_CLASSIC_BOARDS=boards, B98_CLASSIC_FONTS=fonts, B98_CLASSIC_BOARD_FONT_MIX=mixed)
        receipt["boardFontFixtures"] = [boards, fonts, mixed]
        receipt["mixedBoardFontSha256"] = hashlib.sha256((Path(mixed) / "mixed.cdp2").read_bytes()).hexdigest()
    if args.route_pair_fixture:
        fixture, state = (str(path.resolve()) for path in args.route_pair_fixture)
        env.update(B98_CLASSIC_ROUTE_PAIR_FIXTURE=fixture, B98_CLASSIC_ROUTE_PAIR_STATE=state,
                   B98_CLASSIC_ROUTE_ARCHIVE_BASELINE=str(int(args.route_archive_baseline)),
                   B98_CLASSIC_ROUTE_CACHE_REFUSALS=str(int(args.route_cache_refusals)))
        receipt["routePairFixture"] = fixture
        receipt["routePairFixtureSha256"] = hashlib.sha256((Path(fixture) / "fixture.json").read_bytes()).hexdigest()
        receipt["routeCacheRefusals"] = args.route_cache_refusals
    if args.powered_signal_route_plan:
        env["B98_CLASSIC_POWERED_SIGNAL_ROUTE"] = str(args.powered_signal_route_plan.resolve())
        receipt.update(poweredSignalRoutePlan=env["B98_CLASSIC_POWERED_SIGNAL_ROUTE"],
                       poweredSignalRoutePlanSha256=hashlib.sha256(args.powered_signal_route_plan.read_bytes()).hexdigest())
    (source_out / "generated-methods.json").write_text(json.dumps(receipt, indent=2) + "\n", encoding="utf-8")
    command = [sys.executable, "-B", str(runner), "--source", str(source),
               "--candidate", str(args.desktop_runtime), "--out", str(args.out)]
    return subprocess.run(command, env=env, timeout=args.timeout_seconds).returncode


if __name__ == "__main__":
    raise SystemExit(main())
