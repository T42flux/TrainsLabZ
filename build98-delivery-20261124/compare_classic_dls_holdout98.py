#!/usr/bin/env python3
"""Join host conversion, compiled intake and cold Imported Content receipts."""

import argparse
from collections import Counter, defaultdict
import hashlib
import json
from pathlib import Path


def read_lines(path):
    return [json.loads(line) for line in path.read_text(encoding="utf-8-sig").splitlines() if line]


def load_run(host_path, game_path, selection_hash, keys):
    host = json.loads(host_path.read_bytes())
    intake = read_lines(game_path / "intake.jsonl")
    cold = read_lines(game_path / "cold.jsonl")
    a, b = intake[0], cold[0]
    if any(row["selectionSha256"] != selection_hash for row in (host, a, b)):
        raise ValueError("Differing holdout selections")
    if (a["gameSha256"], a["stockIndexSha256"]) != (b["gameSha256"], b["stockIndexSha256"]):
        raise ValueError("Game or stock index changed before the cold run")
    if a["coldRead"] or not b["coldRead"] or a["processId"] == b["processId"]:
        raise ValueError("Expected intake and an independent cold inventory process")
    archives = {row["archiveSha256"]: row for row in intake if row["record"] == "archive"}
    if set(archives) != keys or a["originalArchives"] != len(keys):
        raise ValueError("Intake missed archives from the frozen sample")
    attempts = {row["archiveSha256"]: row for row in intake if row["record"] == "attempt"
                and row["transport"] == "original-cdp"}
    inputs = {row["archiveSha256"]: row["detail"] for row in intake if row["record"] == "input-error"}
    cold_rows = {row["archiveSha256"]: row for row in cold if row["record"] == "cold-inventory"}
    host_rows = {row["sha256"]: row for row in host["attempts"]}
    if set(cold_rows) != keys or set(host_rows) != keys or set(attempts) | set(inputs) != keys:
        raise ValueError("Missing host, intake or cold records")
    return {"game": a["gameSha256"], "stock": a["stockIndexSha256"], "host": host["importerSha256"],
            "hostRows": host_rows, "intakeRows": attempts, "inputErrors": inputs, "coldRows": cold_rows}


def result_for(run, sha, provider):
    host = run["hostRows"][sha]
    intake = run["intakeRows"].get(sha, {})
    cold = run["coldRows"][sha]
    converted = next((row for row in host.get("rows", ()) if row.get("kuid") == provider), {})
    queued = next((row for row in intake.get("expected", ()) if row["provider"] == provider), {})
    visible = next((row for row in cold["expected"] if row["provider"] == provider), {})
    return {
        "hostStatus": converted.get("status"),
        "hostReason": converted.get("reason"),
        "hostMissing": converted.get("missingDependencies", converted.get("missing")),
        "queued": queued.get("queued"),
        "published": queued.get("published"),
        "queueReason": intake.get("queueError"),
        "startupReason": intake.get("startupDiagnostics"),
        "visible": visible.get("visible"),
        "section": visible.get("section"),
        "missingDependencies": visible.get("missingDependencies"),
        "testErrors": [error for error in (host.get("error"), run["inputErrors"].get(sha), cold.get("error")) if error]
    }


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("selection", type=Path)
    cli.add_argument("baseline_host", type=Path)
    cli.add_argument("baseline_game", type=Path)
    cli.add_argument("candidate_host", type=Path)
    cli.add_argument("candidate_game", type=Path)
    cli.add_argument("output", type=Path)
    args = cli.parse_args()
    data = args.selection.read_bytes()
    sha = hashlib.sha256(data).hexdigest()
    cases = json.loads(data)["cases"]
    keys = {case["sha256"] for case in cases}
    runs = {"baseline": load_run(args.baseline_host, args.baseline_game, sha, keys),
            "candidate": load_run(args.candidate_host, args.candidate_game, sha, keys)}
    if runs["baseline"]["stock"] != runs["candidate"]["stock"]:
        raise ValueError("Baseline and candidate used differing stock indexes")
    rows = []
    summary = defaultdict(lambda: defaultdict(Counter))
    for case in cases:
        for entry in case["expected"]:
            provider = entry["provider"]
            kind = entry["requests"][0]["kind"]
            observations = {label: result_for(run, case["sha256"], provider) for label, run in runs.items()}
            for label, row in observations.items():
                counts = summary[kind][label]
                counts["owners"] += 1
                for name, passed in (("converted", row["hostStatus"] == "installed"),
                                     ("queued", row["queued"]), ("published", row["published"]),
                                     ("visible", row["visible"]), ("testErrors", row["testErrors"])):
                    counts[name] += int(bool(passed))
                if row["hostStatus"] is not None:
                    counts["host:" + row["hostStatus"]] += 1
            rows.append({"source": case["path"], "sourceSha256": case["sha256"], "provider": provider,
                         "kind": kind, "hostStratum": case["hostStratum"], **observations})
    with args.output.open("x", encoding="utf-8") as result:
        json.dump({"selectionSha256": sha, "identities": {label: {key: run[key] for key in ("game", "stock", "host")}
                                                        for label, run in runs.items()},
                   "byKind": dict(sorted(summary.items())), "owners": rows}, result, indent=2)
        result.write("\n")


if __name__ == "__main__":
    main()
