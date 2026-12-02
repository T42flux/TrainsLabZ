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
    args = parser.parse_args()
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
    for call in ("ClassicSourceConsists98.TryQueue(", "ClassicSourceConsists98.QueueConfigs("):
        if dispatch.count(call) != 1:
            raise ValueError(f"Generated Activity lost {call}.")

    source_out.mkdir(parents=True)
    source = source_out / "Build98AndroidClassicSafProbe.generated.cs"
    source.write_text(probe.replace(marker, dispatch), encoding="utf-8")
    receipt = {
        "generatedActivity": str(args.activity.resolve()),
        "generatedActivitySha256": hashlib.sha256(args.activity.read_bytes()).hexdigest(),
        "extractedDispatchSha256": hashlib.sha256(dispatch.encode()).hexdigest(),
        "fixture": str(args.fixture.resolve()),
    }
    env = dict(os.environ, B98_ANDROID_CLASSIC_SAF_FIXTURE=str(args.fixture.resolve()))
    if args.envelopes:
        env["B98_ANDROID_CLASSIC_SAF_ENVELOPES"] = str(args.envelopes.resolve())
        receipt["envelopeFixtures"] = env["B98_ANDROID_CLASSIC_SAF_ENVELOPES"]
    (source_out / "generated-methods.json").write_text(json.dumps(receipt, indent=2) + "\n", encoding="utf-8")
    command = [sys.executable, "-B", str(runner), "--source", str(source),
               "--candidate", str(args.desktop_runtime), "--out", str(args.out)]
    return subprocess.run(command, env=env, timeout=120).returncode


if __name__ == "__main__":
    raise SystemExit(main())
