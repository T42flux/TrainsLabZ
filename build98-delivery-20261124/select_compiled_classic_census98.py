#!/usr/bin/env python3
"""Select a bounded batch of exact CDP archives named by the host gap census."""

import argparse
from collections import defaultdict
import hashlib
import json
from pathlib import Path
import sqlite3
import struct

from import_local_kuid98 import cdp_chunk_views, cdp_key, checked_key, label


ROOT = Path(__file__).resolve().parents[1]
SCHEMA = "trainzlab-classic-compiled-census-input/1"
MAX_SOURCE_BYTES = 256 * 1024 * 1024


def digest(data):
    return hashlib.sha256(data).hexdigest()


def archive_case(path, expected):
    size = path.stat().st_size
    if size < 16 or size > MAX_SOURCE_BYTES:
        raise ValueError(f"CDP size outside compiled intake bounds: {size}")
    data = path.read_bytes()
    if len(data) != size or data[:4] != b"ACS$":
        raise ValueError("Invalid CDP signature or changed size")
    version, reserved, length = struct.unpack_from("<III", data, 4)
    if version > 1 or reserved or length != size - 16:
        raise ValueError("Invalid Classic ACS$ header")

    position = 16
    assets = []
    outer = []
    for name, kind, body, frame in cdp_chunk_views(memoryview(data)[16:]):
        outer.append({"name": name, "kind": kind, "offset": position, "length": len(frame)})
        if name == "assets" and kind == 0:
            assets.append((position + len(frame) - len(body), body))
        position += len(frame)
    if len(assets) != 1:
        raise ValueError("Expected one Classic assets container")

    position, body = assets[0]
    owners = []
    for ordinal, (name, kind, _, frame) in enumerate(cdp_chunk_views(body)):
        try:
            key = label(checked_key(*cdp_key(name))) if kind == 0 else None
        except (TypeError, ValueError):
            key = None
        owners.append({"ordinal": ordinal, "name": name, "key": key, "kind": kind,
                       "offset": position, "length": len(frame), "sha256": digest(frame)})
        position += len(frame)

    matches = defaultdict(list)
    for owner in owners:
        matches[owner["key"]].append(owner["ordinal"])
    return {"path": str(path), "length": size, "sha256": digest(data), "headerVersion": version,
            "outerFrames": outer, "originalOwners": owners,
            "expected": [{**entry, "ownerOrdinals": matches[entry["provider"]]}
                         for entry in expected]}


def pair_rows(rows, index):
    pairs = defaultdict(dict)
    issues = []
    locations = {}
    for row in rows:
        base, version = row["provider"].rsplit(":", 1)
        user, content = map(int, base.split(":"))
        _, _, version = checked_key(user, content, int(version))
        if base not in locations:
            locations[base] = list(index.execute("SELECT path, rev FROM cdp WHERE kuid = ?", (base,)))
        filename = row["source"].removeprefix("cdp:").casefold()
        candidates = sorted({(ROOT / path).resolve() for path, revision in locations[base]
                             if Path(path).name.casefold() == filename
                             and checked_key(user, content, revision or 0)[2] == version})
        if len(candidates) != 1:
            issues.append({"row": row, "reason": "ambiguous archive" if candidates else "archive absent from index",
                           "candidates": list(map(str, candidates))})
            continue
        providers = pairs[candidates[0]]
        entry = providers.setdefault(row["provider"], {"provider": row["provider"], "requests": []})
        entry["requests"].append(row)
    return pairs, issues


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("census", type=Path)
    parser.add_argument("out", type=Path, help="Fresh JSON selection receipt")
    parser.add_argument("--index", type=Path, default=ROOT / "wq-index/wq.sqlite")
    parser.add_argument("--offset", type=int, default=0, help="Skip this many uniquely paired archives")
    parser.add_argument("--limit", type=int, default=12, help="Maximum original archives in this batch (1–64)")
    parser.add_argument("--isolation-limit", type=int, default=16, help="Maximum diagnostic owner envelopes (0–64)")
    parser.add_argument("--kind", action="append", default=[], help="Include only this census kind (repeatable)")
    parser.add_argument("--asset", action="append", default=[], help="Include this requested or provider KUID (repeatable)")
    args = parser.parse_args()
    if args.offset < 0 or not 1 <= args.limit <= 64 or not 0 <= args.isolation_limit <= 64:
        parser.error("offset must be nonnegative, limit must be 1–64, isolation limit must be 0–64")
    source = args.census.read_bytes()
    census = json.loads(source.decode("utf-8-sig"))
    rows = [row for row in census["assets"] if row["needs"] == [] and row.get("provider")
            and (row.get("source") or "").startswith("cdp:")
            and (not args.kind or row.get("kind") in args.kind)
            and (not args.asset or {row["asset"], row["provider"]}.intersection(args.asset))]
    with sqlite3.connect(args.index.resolve().as_uri() + "?mode=ro", uri=True) as index:
        pairs, issues = pair_rows(rows, index)

    ordered = sorted(pairs, key=lambda path: (path.name.casefold(), str(path).casefold()))
    cases = []
    for path in ordered[args.offset:args.offset + args.limit]:
        providers = sorted(pairs[path].values(), key=lambda item: item["provider"])
        try:
            cases.append(archive_case(path, providers))
        except (OSError, UnicodeError, ValueError) as error:
            issues.append({"path": str(path), "expected": providers, "reason": str(error)})

    result = {"schema": SCHEMA, "census": {"path": str(args.census.resolve()), "sha256": digest(source),
                                          "schema": census.get("schema")},
              "index": str(args.index.resolve()), "hostRows": len(rows), "archiveCandidates": len(ordered),
              "offset": args.offset, "limit": args.limit, "isolationLimit": args.isolation_limit,
              "kinds": args.kind, "requestedAssets": args.asset, "selectionIssues": issues, "cases": cases}
    args.out.parent.mkdir(parents=True, exist_ok=True)
    with args.out.open("x", encoding="utf-8") as stream:
        json.dump(result, stream, ensure_ascii=False, indent=2)
        stream.write("\n")
    print(f"{len(cases)} archives selected from {len(ordered)} for {len(rows)} host rows, {len(issues)} selection issues")
    return 0 if cases else 1


if __name__ == "__main__":
    raise SystemExit(main())
