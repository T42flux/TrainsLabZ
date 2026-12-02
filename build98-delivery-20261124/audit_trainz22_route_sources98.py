"""Audit pinned external routes and their exact local KUID dependencies without installing them."""

import argparse
from collections import Counter, defaultdict, deque
from contextlib import ExitStack
from hashlib import sha256
import json
import math
from pathlib import Path
import re
import struct
import tempfile

from import_local_kuid98 import (SOURCE_ERRORS, config_key, folder_key, label, make_source,
                                 scalar, scan_cdp, scan_folder, unsupported)
from cdp_source import cdp_assets, extract_asset
from chump_read import decode_kuid, parse_chump
from gnd_read import parse_gnd
from prepare_local_vehicle98 import Corpus
from spline_semantics import validate_trk


ROUTES = {"mv2iyefl547.cdp": (946830, 100004, 0), "xv5kjrq51482.cdp": (44700, 829045, 1)}
RESTRICTED = re.compile(r"\bpayware\b|\bpaid content\b|\brequires purchase\b", re.I)


def restricted(config):
    for name in ("payware", "is-payware", "payware-status", "privileges", "drm"):
        value = str(scalar(config, name, "0")).strip().casefold()
        if value not in {"0", "", "false"}:
            return f"{name}={value}"
    for name in ("license", "description", "username"):
        match = RESTRICTED.search(str(config.get(name, "")))
        if match:
            return f"{name}: {match[0]}"
    return None


def refs(source):
    for table, keys in source.dependencies():
        for key in keys:
            yield key, table != "optional-kuid-table"
    fields = {"map": ("region", "water"), "profile": ("map-kuid",)}
    for field in fields.get(source.kind, ()):
        value = source.config.get(field)
        if value is None or value == {"kuid": "-1:4294967295", "version": 127}:
            continue
        yield config_key(value), True


def scan_pc_cache(profiles, errors):
    candidates = defaultdict(list)
    totals = {}
    for profile in profiles:
        cache = profile / "cache/internet"
        files = sorted(path for path in cache.iterdir()
                       if path.suffix.casefold() in {".cdp", ".cdp2"} and ".tzarc" not in path.name.casefold())
        for path in files:
            try:
                for source in scan_cdp(path, errors):
                    source.extract = None
                    candidates[source.key].append(source)
            except SOURCE_ERRORS as error:
                errors.append({"source": str(path), "reason": str(error) or type(error).__name__})
        totals[str(profile)] = len(files)
    return candidates, totals


def scan_loose(roots, errors):
    found = defaultdict(list)
    for root in roots:
        for path in sorted(root.iterdir()):
            if ".tzarc" in path.name.casefold() or not path.is_dir():
                continue
            try:
                source = scan_folder(path)
                found[source.key].append(source)
            except SOURCE_ERRORS as error:
                errors.append({"source": str(path), "reason": str(error) or type(error).__name__})
    return found


def mark_excluded(profiles):
    excluded = defaultdict(list)
    for profile in profiles:
        for directory in (profile / "original", profile / "local"):
            for bucket in directory.glob("hash-*"):
                for path in bucket.iterdir():
                    name = path.name.casefold()
                    if ".tzarc" in name and (key := folder_key(name.split(".tzarc", 1)[0])) is not None:
                        excluded[key].append(str(path))
    return excluded


def read_route(cdp, key, temporary):
    archive_asset, = [asset for asset in cdp_assets(cdp) if asset["key"] == key]
    config = archive_asset["config"]
    if reason := restricted(config):
        raise ValueError(f"Route source is rights-restricted: {reason}")
    destination = temporary / cdp.stem
    if destination.is_dir():
        with tempfile.TemporaryDirectory(dir=temporary, prefix="recheck-") as scratch:
            reference = Path(scratch) / cdp.stem
            members = extract_asset(archive_asset, reference)
            for path in reference.rglob("*"):
                if path.is_file() and path.read_bytes() != (destination / path.relative_to(reference)).read_bytes():
                    raise ValueError(f"Retained source differs from the CDP: {path.name}")
    else:
        members = extract_asset(archive_asset, destination)
    for member in members:
        path = destination / member["path"]
        if path.name.startswith("mapfile."):
            data = path.read_bytes()
            member["header"] = data[:24].hex()
            if data.startswith(b"GND"):
                member["terrainVersion"] = data[3]
                member["boards"] = struct.unpack_from("<I", data, 4)[0]
            if path.suffix in {".trk", ".obs"}:
                member["headerWords"] = list(struct.unpack_from("<III", data))
    formats = {}
    for name, read in (("mapfile.gnd", read_ground), ("mapfile.trk", read_track)):
        try:
            formats[name] = read(destination / name)
        except SOURCE_ERRORS as error:
            formats[name] = {"refused": str(error) or type(error).__name__}
    names = config.get("string-table", {})
    return {"source": str(cdp), "sourceSha256": sha256(cdp.read_bytes()).hexdigest(),
            "configSha256": sha256(archive_asset["configBytes"]).hexdigest(),
            "trainzBuild": scalar(config, "trainz-build"), "name": scalar(config, "username"),
            "identity": label(key), "description": scalar(config, "description"),
            "rightsIndicator": restricted(config), "license": config.get("license"), "files": members,
            "existingDecoderChecks": formats,
            "authoringNameTable": names, "directTableEntries": len(config["kuid-table"]),
            "extractFolderName": destination.name}


def stored_kuid(data):
    # Native record streams store content first. Config chunks store the packed user first.
    key = decode_kuid(data[4:8] + data[:4])
    return label(key)


def read_ground(path):
    version, sections, meta = parse_gnd(path)
    textures = Counter(stored_kuid(struct.pack("<II", t["kuid_low"], t["kuid_high"]))
                       for section in sections for t in section.tex_table if t["usage"])
    return {"version": version, "boards": len(sections),
            "classicHeightCount": sum(len(section.heights) for section in sections),
            "finiteHeights": all(math.isfinite(height) for section in sections for height in section.heights),
            "boardsEndingAtMinimapOffset": sum(row["bytesConsumed"] == row["bytesToMinimap"] for row in meta["sections"]),
            "terrainTextureBoardCounts": textures}


def read_track(path):
    data = path.read_bytes()
    header, rows = validate_trk(data)
    return {"header": header[:3], "records": len(rows), "classes": Counter(tag for tag, _, _ in rows),
            "trackAndSplineResourceCounts": Counter(stored_kuid(data[offset + 4:offset + 12])
                                                    for tag, offset, _ in rows if tag in {"tSkt", "rBkt"})}


def scan_archive_asset(asset, key):
    origin = f"{asset.path}/{asset.root}"
    return make_source(origin, key, parse_chump(asset.read("config.chump")), None)


def closure(root, sources, legacy, installed, excluded, revisions):
    inspected = {}
    direct = {key for key, required in refs(root) if required}
    pending = deque((key, root.key, required) for key, required in sorted(set(refs(root))))
    while pending:
        key, parent, required = pending.popleft()
        if key in inspected:
            inspected[key]["references"].append([label(parent), required])
            continue
        row = {"kuid": label(key), "references": [[label(parent), required]]}
        inspected[key] = row
        if key in excluded:
            row["excludedArchiveFilenames"] = excluded[key]
        if key in installed:
            row["stagedResourceIndex"] = installed[key]
        local = list(sources.get(key, []))
        for asset in legacy.assets.get(key, []):
            try:
                local.append(scan_archive_asset(asset, key))
            except SOURCE_ERRORS as error:
                row.setdefault("unreadableArchiveConfigs", []).append({
                    "source": f"{asset.path}/{asset.root}", "reason": str(error) or type(error).__name__})
        row["candidates"] = [{"source": s.origin, "name": s.name, "kind": s.kind,
                              "rightsIndicator": restricted(s.config)} for s in local]
        accepted = [s for s in local if not restricted(s.config)]
        distinct = {json.dumps(s.config, sort_keys=True) for s in accepted}
        if len(distinct) == 1:
            chosen = accepted[0]
            row.update(status="exact-local-config", selected=chosen.origin,
                       name=chosen.name, kind=chosen.kind, genericImporterLimitation=unsupported(chosen),
                       runtimeClass=scalar(chosen.config, "class"), script=scalar(chosen.config, "script"))
            try:
                for dep, dep_required in sorted(set(refs(chosen))):
                    pending.append((dep, key, dep_required))
            except SOURCE_ERRORS as error:
                row["dependencyParseError"] = str(error) or type(error).__name__
        elif key in installed and not local:
            row.update(status="staged-index-only")
        elif len(distinct) > 1:
            row.update(status="conflicting-local-configs")
        elif local:
            row.update(status="rights-indicator")
        else:
            row.update(status="unsupported-archive-only" if key in excluded else "missing-exact-local-source")
            if other := revisions.get(key[:2], set()) - {key[2]}:
                row["otherLocalRevisions"] = sorted(other)
    required_rows = [row for key, row in inspected.items() if key in direct]
    return {"directStatus": dict(Counter(row["status"] for row in required_rows)),
            "directKinds": dict(Counter(row.get("kind", "unclassified") for row in required_rows)),
            "allStatus": dict(Counter(row["status"] for row in inspected.values())),
            "direct": sorted(map(label, direct)), "dependencies": [inspected[key] for key in sorted(inspected)]}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--profile", action="append", required=True, type=Path)
    parser.add_argument("--loose-root", action="append", default=[], type=Path)
    parser.add_argument("--legacy", required=True, type=Path)
    parser.add_argument("--staged-index", required=True, type=Path)
    parser.add_argument("--extract-root", type=Path, help="Retain the unmodified native route members and original config")
    parser.add_argument("--out", required=True, type=Path)
    args = parser.parse_args()
    errors = []
    sources, totals = scan_pc_cache(args.profile, errors)
    cdps = Counter(source.kind for candidates in sources.values() for source in candidates)
    for key, found in scan_loose(args.loose_root, errors).items():
        sources[key].extend(found)
    excluded = mark_excluded(args.profile)
    index = json.loads(args.staged_index.read_bytes())
    installed = {tuple(row[:3]): row[3:] for row in index["assets"]}
    archives = [*sorted(args.legacy.glob("*.ja")), *sorted((args.legacy / "Builtin").glob("*.ja"))]
    report = {"schema": "trainzlab-trs22-route-source-audit/1", "cdpCounts": totals, "cdpKinds": cdps,
              "looseRoots": list(map(str, args.loose_root)), "legacyArchives": list(map(str, archives)),
              "stagedIndex": str(args.staged_index), "stagedIndexSha256": sha256(args.staged_index.read_bytes()).hexdigest(),
              "routes": [], "sourceErrors": errors}
    with ExitStack() as scope:
        legacy = Corpus(archives, scope)
        if args.extract_root is None:
            destination = Path(scope.enter_context(tempfile.TemporaryDirectory(dir=args.out.parent, prefix="route-intake-")))
        else:
            destination = args.extract_root
            destination.mkdir(exist_ok=True)
            report["retainedNativeExtracts"] = str(destination.absolute())
        revisions = defaultdict(set)
        for user, content, version in set(sources) | set(legacy.assets) | set(installed):
            revisions[user, content].add(version)
        for name, key in ROUTES.items():
            cdp = args.profile[0] / "cache/internet" / name
            root, = [s for s in sources[key] if s.origin == str(cdp)]
            print(f"Decoding {root.name} ({label(key)})", flush=True)
            route = read_route(cdp, key, destination)
            route.update(closure(root, sources, legacy, installed, excluded, revisions))
            report["routes"].append(route)
            print(route["directStatus"], route["allStatus"], flush=True)
        report["readableProfiles"] = [
            {"kuid": label(source.key), "name": source.name, "source": source.origin,
             "mapKuid": source.config.get("map-kuid")}
            for candidates in sources.values() for source in candidates if source.kind == "profile"]
    with args.out.open("x", encoding="utf-8") as output:
        json.dump(report, output, indent=2)
        output.write("\n")


if __name__ == "__main__":
    main()
