#!/usr/bin/env python3
"""Freeze a balanced, previously untested local DLS archive holdout."""

import argparse
from collections import Counter, defaultdict
from decimal import Decimal, InvalidOperation
import json
from pathlib import Path
import re
import sqlite3

from select_compiled_classic_census98 import ROOT, SCHEMA, archive_case, digest, pair_rows


KUID = re.compile(r"(-?\d+):(\d+)(?::\d+)?")
SHA256 = re.compile(r"[0-9a-f]{64}")
KUID_FIELDS = {"asset", "provider", "kuid", "key", "originalOwner", "configKuid"}
ARCHIVE_FIELDS = {"archive", "path", "source"}


def family(value):
    match = KUID.fullmatch(value or "")
    return match.groups() if match else None


def exclusions(paths):
    names, families, hashes = set(), set(), set()

    def collect(node):
        if isinstance(node, list):
            for child in node:
                collect(child)
        elif isinstance(node, dict):
            for field, value in node.items():
                if not isinstance(value, str):
                    collect(value)
                elif field in ARCHIVE_FIELDS and value.lower().endswith((".cdp", ".cdp2")):
                    names.add(Path(value.removeprefix("cdp:")).name.casefold())
                elif field in KUID_FIELDS and (key := family(value)):
                    families.add(key)
                elif field in {"sha256", "archiveSha256"} and SHA256.fullmatch(value):
                    hashes.add(value)

    for path in paths:
        source = path.read_text(encoding="utf-8-sig")
        if path.suffix == ".jsonl":
            for line in source.splitlines():
                if line.strip():
                    collect(json.loads(line))
        else:
            collect(json.loads(source))
    return names, families, hashes


def eligible(row):
    try:
        build = Decimal(row.get("build") or "")
        if not build.is_finite() or build > Decimal("3.8"):
            return False
    except InvalidOperation:
        return False
    needs = {str(need).casefold() for need in row["needs"]}
    excluded = any("speedtree" in need or ".srt" in need or "pbr" in need or
                   need in {"rights-restricted", "newer than trainz 12"} for need in needs)
    return not excluded and row["kind"] not in {"map", "profile", "tni-render-plugin"}


def freeze(census, index_path, archive_root, excluded, count, seed):
    names, prior_families, prior_hashes = exclusions(excluded)
    rows = [row for row in census["assets"] if row.get("provider") and row.get("source", "").startswith("cdp:")]
    with sqlite3.connect(index_path.as_uri() + "?mode=ro", uri=True) as index:
        pairs, issues = pair_rows(rows, index)
    strata = defaultdict(lambda: defaultdict(list))
    skipped = Counter()
    for path, providers in pairs.items():
        if not path.is_relative_to(archive_root) or path.name.casefold() in names:
            continue
        requests = [row for entry in providers.values() for row in entry["requests"]]
        if any(family(row["provider"]) in prior_families or not eligible(row) for row in requests):
            skipped["prior or out-of-scope owner"] += 1
            continue
        blocked = [row for row in requests if row["needs"]]
        stratum = "host-blocked" if blocked else "host-ready"
        kind = min(row["kind"] for row in blocked or requests)
        order = digest(f"{seed}\0{path.name.casefold()}".encode())
        strata[stratum][kind].append((order, path, providers))

    picked, selected_families, selected_hashes = [], set(), set()
    for stratum in ("host-ready", "host-blocked"):
        kinds = {kind: iter(sorted(entries)) for kind, entries in sorted(strata[stratum].items())}
        chosen = 0
        while chosen < count and kinds:
            for kind, entries in list(kinds.items()):
                for _, path, providers in entries:
                    try:
                        case = archive_case(path, sorted(providers.values(), key=lambda row: row["provider"]))
                    except (OSError, UnicodeError, ValueError) as error:
                        issues.append({"path": str(path), "reason": str(error)})
                        continue
                    owners = [family(owner["key"]) for owner in case["originalOwners"]]
                    current = set(owners)
                    if (None in current or len(owners) != len(case["expected"]) or
                            any(len(row["ownerOrdinals"]) != 1 for row in case["expected"])):
                        skipped["unclassified or ambiguous archive member"] += 1
                        continue
                    if current & (prior_families | selected_families) or case["sha256"] in prior_hashes | selected_hashes:
                        skipped["prior or duplicate owner or archive"] += 1
                        continue
                    case.update(hostStratum=stratum, sampleKind=kind)
                    picked.append(case)
                    selected_families.update(current)
                    selected_hashes.add(case["sha256"])
                    chosen += 1
                    break
                else:
                    del kinds[kind]
                if chosen == count:
                    break
        if chosen != count:
            raise ValueError(f"Only {chosen} distinct {stratum} archives match the requested {count}")
    return picked, issues, skipped


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("census", type=Path)
    cli.add_argument("out", type=Path)
    cli.add_argument("--archive-root", type=Path, required=True)
    cli.add_argument("--index", type=Path, default=ROOT / "wq-index/wq.sqlite")
    cli.add_argument("--exclude", type=Path, action="append", required=True)
    cli.add_argument("--count", type=int, default=24, help="archives per stratum")
    cli.add_argument("--seed", default="build98-dls-holdout-v1")
    args = cli.parse_args()
    if not 1 <= args.count <= 32:
        cli.error("--count must be between 1 and 32")
    source = args.census.read_bytes()
    census = json.loads(source)
    cases, issues, skipped = freeze(census, args.index.resolve(), args.archive_root.resolve(),
                                    args.exclude, args.count, args.seed)
    receipt = {"schema": SCHEMA, "census": {"path": str(args.census.resolve()), "sha256": digest(source)},
               "selection": {"seed": args.seed, "root": str(args.archive_root.resolve()), "countPerStratum": args.count,
                             "excludedInputs": {str(path.resolve()): digest(path.read_bytes()) for path in args.exclude},
                             "routePolicy": "linked map and session sets use prepared route import separately",
                             "skipped": dict(skipped)},
               "index": str(args.index.resolve()), "isolationLimit": 0, "selectionIssues": issues, "cases": cases}
    args.out.parent.mkdir(parents=True, exist_ok=True)
    with args.out.open("x", encoding="utf-8") as stream:
        json.dump(receipt, stream, ensure_ascii=False, indent=2)
        stream.write("\n")
    print(json.dumps({"archives": len(cases), "kinds": dict(Counter(case["sampleKind"] for case in cases)),
                      "strata": dict(Counter(case["hostStratum"] for case in cases)),
                      "bytes": sum(case["length"] for case in cases), "selectionIssues": len(issues)}))


if __name__ == "__main__":
    main()
