"""Build route spline inputs from the map's actual TRK graph and source-bound asset configs."""

import argparse
from collections import Counter, defaultdict
from contextlib import ExitStack
from hashlib import sha256
import json
import math
from pathlib import Path
import struct
import sys

from import_local_kuid98 import label, scalar, scan_cdp
from normalize_local_route_obs98 import packed_kuid
from normalize_local_route_track98 import normalize_track, validate_trk
from prepare_local_vehicle98 import Corpus
from audit_trainz22_route_sources98 import restricted
from spline_semantics import spline_class


def track_members(raw):
    _, frames = validate_trk(raw)
    links, carried = {}, {}
    for kind, at, identity in frames:
        if kind in ("tSkt", "rBkt"):
            links[identity] = kind, packed_kuid(*struct.unpack_from("<2I", raw, at + 4))
        if kind == "rBkt":
            extent, = struct.unpack_from("<I", raw, at + 12)
            label_length, = struct.unpack_from("<I", raw, at + 45)
            count_at = at + 49 + label_length
            count = raw[count_at]
            if count_at + 1 + count * 12 != at + 16 + extent:
                raise ValueError(f"Unexpected bridge child extent at {identity}")
            carried[identity] = [struct.unpack_from("<I", raw, count_at + 9 + i * 12)[0]
                                 for i in range(count)]
    return links, carried


def saved_bridge_lanes(raw, carried):
    """Read each saved owner, ordered child identity and child direction."""
    _, frames = validate_trk(raw)
    stretches = {identity: struct.unpack_from("<II", raw, offset + 20)
                 for tag, offset, identity in frames if tag == "tSkt"}
    lanes = {}
    for tag, offset, parent in frames:
        if tag != "rBkt":
            continue
        name_length, = struct.unpack_from("<I", raw, offset + 45)
        at = offset + 49 + name_length
        children = []
        for index in range(raw[at]):
            start, finish, child = struct.unpack_from("<III", raw, at + 1 + index * 12)
            endpoints = stretches.get(child)
            if child in lanes or endpoints is None or {start, finish} != set(endpoints):
                raise ValueError(f"Bridge {parent} has a repeated or mismatched lane {child}")
            lanes[child] = (parent, (start, finish) == endpoints[::-1])
            children.append(child)
        if children != carried[parent]:
            raise ValueError(f"Bridge {parent} child order changed")
    return lanes


def source_configs(keys, export_paths, legacy):
    candidates = defaultdict(list)
    errors = []
    for path in export_paths:
        for source in scan_cdp(path, errors):
            key = label(source.key)
            if key in keys:
                candidates[key].append((source.config, source.origin))
    for key in keys - candidates.keys():
        for asset in legacy.assets.get(tuple(map(int, key.split(":"))), ()):
            from import_local_kuid98 import parse_chump
            candidates[key].append((parse_chump(asset.read("config.chump")), f"{asset.path}/{asset.root}"))
    result = {}
    for key, sources in candidates.items():
        acceptable = [(cfg, path) for cfg, path in sources if not restricted(cfg)]
        if acceptable and len({json.dumps(cfg, sort_keys=True) for cfg, _ in acceptable}) == 1:
            result[key] = acceptable[0]
    return result, errors


def prepare(raw, plan, configs):
    links, carried = track_members(raw)
    dependencies = {row["wireKuid"]: row.get("bindingKuid") for row in plan["resources"]}
    counts = Counter(key for _, key in links.values())
    roles = {}
    for wire, count in counts.items():
        binding = dependencies.get(wire)
        if binding not in configs:
            roles[wire] = dict(bindingKuid=binding, spanCount=count, status="missing-readable-config")
            continue
        cfg, source = configs[binding]
        role, evidence = spline_class(cfg)
        if evidence is None and cfg.get("kind") in ("track", "bridge"):
            if scalar(cfg, "istrack") == 0 and scalar(cfg, "isroad", 0) == 0:
                evidence = "authored nonrail, nonroad shape"
        roles[wire] = dict(bindingKuid=binding, spanCount=count, status="readable-config", source=source,
                           role=role, roleEvidence=evidence, config=cfg, bridgeChildIds=[])
    for parent, children in carried.items():
        source = roles[links[parent][1]]
        if source["status"] == "readable-config":
            source["bridgeChildIds"].append(dict(parent=parent, children=children,
                childResources=[links[child][1] for child in children]))
            source["roleEvidence"] = "saved native bridge child resource"
    return roles


def exporter_key(kuid):
    author, identity, revision = map(int, kuid.split(":"))
    bits = (author & 0x1ffffff) | (revision << 25)
    if bits & 0x80000000:
        bits -= 1 << 32
    return identity, bits


def export_geometry(route, track, destination, roles, *, bridge_lanes=None):
    if destination.exists():
        raise FileExistsError(destination)
    missing = [k for k, row in roles.items() if row["status"] != "readable-config" or row["roleEvidence"] is None]
    if missing:
        raise ValueError("Missing source config or spline class evidence: " + ", ".join(sorted(missing)))
    original_args = sys.argv
    try:
        # Reuse the installed map export's geometry, file layout and validations.
        sys.argv = ["struct22_build.py", "--route", str(route), "--out", str(destination)]
        if bridge_lanes is None:
            import struct22_build as geometry
        else:
            from struct22_explicit_bridge_lanes_r62298 import load

            geometry = load()
            geometry.explicit_bridge_lanes = bridge_lanes
    finally:
        sys.argv = original_args
    geometry.TRK = str(track)

    def source_styles(stretches, bridges):
        records = {row["ser"]: row for row in stretches + bridges}
        _, _, positions, _, _ = geometry.parse_trk()
        geometry.STYLE_CLASS.clear()
        geometry.BRIDGE_RAIL.clear()
        geometry.ROAD_BRIDGES.clear()
        geometry.BRIDGE_TRACK_KUIDS.clear()
        rows = {}
        for wire, row in roles.items():
            resource = exporter_key(wire)
            role = row["role"]
            cfg = row["config"]
            if row["bridgeChildIds"]:
                child_resources = {child for owner in row["bridgeChildIds"] for child in owner["childResources"]}
                if len(child_resources) != 1:
                    raise ValueError(f"Unresolved ordered bridge child resource for {wire}")
                child, = child_resources
                child_key = exporter_key(child)
                role = roles[child]["role"]
                if role not in ("rail", "road"):
                    raise ValueError(f"Nontransport bridge lane needs an explicit exporter for {wire}")

                def longest_endpoint_offset(owner):
                    parent = records[owner["parent"]]
                    a, b = positions[parent["X"]], positions[parent["Y"]]
                    values = []
                    for identity in owner["children"]:
                        lane = records[identity]
                        c, d = positions[lane["X"]], positions[lane["Y"]]
                        values.append(min(max(math.dist(a, c), math.dist(b, d)),
                                          max(math.dist(a, d), math.dist(b, c))))
                    return max(values)

                offsets = [longest_endpoint_offset(owner) for owner in row["bridgeChildIds"]]
                offsets.extend(abs(float(offset)) for offset in cfg.get("trackoffsets", ()))
                geometry.BRIDGE_TRACK_KUIDS.add(child_key)
                bridge_type = geometry.BRIDGE_RAIL if role == "rail" else geometry.ROAD_BRIDGES
                bridge_type.add(resource)
                geometry.BRIDGE_SOURCE_CONFIGS[resource] = dict(
                    track=child_key, surfaceGuide=str(scalar(cfg, "type", "")).casefold() == "rails",
                    maxOffset=max(offsets) + .01)
            geometry.STYLE_CLASS[resource] = role
            rows[f"{resource[1]}:{resource[0]}"] = dict(
                kind=cfg["kind"], **{"class": role}, roleEvidence=row["roleEvidence"],
                bindingKuid=row["bindingKuid"], source=row["source"])
        (destination / "source_style_classes.json").write_text(json.dumps(rows, indent=2) + "\n", encoding="utf-8")
        return {exporter_key(key): row["config"] for key, row in roles.items()}

    geometry.configure_source_styles = source_styles
    if geometry.main() != 0:
        raise ValueError("Existing source spline geometry export failed")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--route", type=Path, required=True)
    parser.add_argument("--canonical-track", type=Path, help="Checked normalized TRK for a legacy map")
    parser.add_argument("--binding", type=Path, required=True)
    parser.add_argument("--audit", type=Path, required=True)
    parser.add_argument("--mobile-ja", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--geometry", type=Path, help="Generate the legacy renderer's graph export after all roles resolve")
    parser.add_argument("exports", type=Path, nargs="+")
    args = parser.parse_args()
    plan = json.loads(args.binding.read_bytes())
    if plan["route"] not in ("44700:829045:1", "44700:800045:6"):
        parser.error("This builder expects one of the two verified Northbay County sources")
    track = args.route / "mapfile.trk"
    raw = track.read_bytes()
    if sha256(raw).hexdigest() != plan["hashes"]["mapfile.trk"]:
        raise ValueError("Native route track differs from its approved binding plan")
    canonical, _ = normalize_track(raw)
    if args.canonical_track is not None:
        track = args.canonical_track
        if canonical != track.read_bytes():
            raise ValueError("Prepared track differs from the checked native class conversion")
    elif canonical != raw:
        parser.error("Supply the independently prepared --canonical-track for a legacy map")
    base = json.loads(args.audit.read_bytes())
    required = {row["bindingKuid"] for row in plan["resources"] if row["trackSpans"] and "bindingKuid" in row}
    archives = [*args.mobile_ja.glob("*.ja"), *(args.mobile_ja / "builtin").glob("*.ja"),
                *map(Path, base["legacyArchives"])]
    with ExitStack() as scope:
        configs, errors = source_configs(required, args.exports, Corpus(archives, scope))
    roles = prepare(canonical, plan, configs)
    status = dict(Counter(row["status"] for row in roles.values()))
    result = dict(route=plan["route"], trackSha256=sha256(raw).hexdigest(),
                  canonicalTrackSha256=sha256(canonical).hexdigest(), styles=roles,
                  sourceErrors=errors, statuses=status)
    with args.out.open("x", encoding="utf-8") as output:
        json.dump(result, output, indent=2)
        output.write("\n")
    print(json.dumps(status))
    if args.geometry:
        export_geometry(args.route, track, args.geometry, roles)


if __name__ == "__main__":
    main()
