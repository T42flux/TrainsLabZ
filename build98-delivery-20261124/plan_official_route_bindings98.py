"""Bind observed Classic route resources to the official Content Manager dependency heads."""

import argparse
from collections import Counter, defaultdict
from hashlib import sha256
import json
from pathlib import Path
import re
import struct

from audit_trainz22_route_sources98 import read_ground
from import_local_kuid98 import config_key, label
from normalize_local_route_obs98 import HEADER9, TRAILER9, packed_kuid
from normalize_local_route_track98 import normalize_track, validate_trk
from read_legacy_route_obs98 import HEADER, read_legacy_obs


def dependency_heads(data):
    pattern = re.compile(r"^\s*; (<kuid2?:-?\d+:\d+(?::\d+)?>)\s*:", re.I)
    values = defaultdict(set)
    for line in data.decode("utf-8-sig").splitlines():
        if match := pattern.match(line):
            key = config_key(match.group(1))
            values[key[:2]].add(key)
    if not values:
        raise ValueError("Expected an official list-dependencies receipt")
    return values


def explicit_resolutions(data):
    command = re.compile(r'^; <NULL> : list-latest-versions "(<kuid2?:-?\d+:\d+(?::\d+)?>)"$', re.I)
    result = re.compile(r"^\s*; (<kuid2?:-?\d+:\d+(?::\d+)?>)\s*:", re.I)
    choices = defaultdict(set)
    requested = None
    for line in data.decode("utf-8-sig").splitlines():
        if match := command.match(line):
            requested = label(config_key(match.group(1)))
        elif line.startswith(("; <NULL>", "OK ")):
            requested = None
        elif requested is not None and (match := result.match(line)):
            choices[requested].add(label(config_key(match.group(1))))
    return {key: next(iter(rows)) for key, rows in choices.items() if len(rows) == 1}


def actor_records(data):
    if data.startswith(HEADER):
        for actor in read_legacy_obs(data):
            yield actor.id, actor.tag, actor.content, actor.packed_user
        return
    if not data.startswith(HEADER9) or not data.endswith(TRAILER9):
        raise ValueError("Expected a complete monolithic OBS9 source")
    ids = set()
    at = len(HEADER9)
    end = len(data) - len(TRAILER9)
    while at + 20 <= end:
        identity, tag, content, packed_user, size = struct.unpack_from("<I4sIII", data, at)
        at += 20 + size
        if identity in ids or at > end or size < 1:
            raise ValueError(f"Invalid OBS9 actor extent or repeated ID {identity}")
        ids.add(identity)
        yield identity, tag, content, packed_user
    if at != end:
        raise ValueError("Unconsumed OBS9 actor bytes")


def actor_usage(data):
    usage = defaultdict(Counter)
    for _, tag, content, packed_user in actor_records(data):
        usage[packed_kuid(content, packed_user)][tag.decode("ascii")] += 1
    return usage


def bindings(route, dependencies, audit, confirmed):
    spec = json.loads((route / "config.json").read_bytes())
    route_key = label(config_key(spec["kuid"]))
    row, = (entry for entry in audit.get("rows", audit.get("routes", []))
            if entry.get("kuid", entry.get("identity")) == route_key)
    lookup = {entry["kuid"]: entry for entry in row["dependencies"]}
    track_path, ground_path, obs_path = (route / f"mapfile.{ext}" for ext in ("trk", "gnd", "obs"))
    normalized, _ = normalize_track(track_path.read_bytes())
    _, frames = validate_trk(normalized)
    tracks = Counter(packed_kuid(*struct.unpack_from("<2I", normalized, offset + 4))
                     for tag, offset, _ in frames if tag in ("tSkt", "rBkt"))
    ground = read_ground(ground_path)["terrainTextureBoardCounts"]
    actors = actor_usage(obs_path.read_bytes())
    result = []
    for wire in sorted(tracks.keys() | ground.keys() | actors.keys()):
        key = tuple(map(int, wire.split(":")))
        candidates = sorted(value for value in dependencies.get(key[:2], ()) if value[2] >= key[2])
        usage = {"trackSpans": tracks.get(wire, 0), "groundBoardUses": ground.get(wire, 0),
                 "actorTags": dict(actors.get(wire, {}))}
        observation = dict(wireKuid=wire, **usage)
        if wire == "-1:4294967295:127":
            result.append(dict(observation, status="source-null-resource"))
            continue
        if wire in confirmed:
            binding = confirmed[wire]
            result.append(dict(observation, bindingKuid=binding, status="explicit-official-resolution",
                               localEvidence=lookup.get(binding, {}).get("status", "not-in-exact-source-audit")))
            continue
        if not candidates:
            local = lookup.get(wire, {}).get("status")
            if local in ("exact-local-config", "staged-index-only"):
                result.append(dict(observation, bindingKuid=wire, status="authored-identity", localEvidence=local))
                continue
            result.append(dict(observation, status="missing-official-binding",
                               localEvidence=local))
            continue
        binding = label(candidates[-1])
        result.append(dict(observation, bindingKuid=binding, status="official-identity" if binding == wire
                           else "official-same-asset-head", localEvidence=lookup.get(binding, {}).get("status",
                                                                                "not-in-exact-source-audit")))
    return dict(route=route_key, hashes={p.name: sha256(p.read_bytes()).hexdigest()
                                        for p in (track_path, ground_path, obs_path)},
                resources=result,
                statuses=dict(Counter(entry["status"] for entry in result)))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("route", type=Path)
    parser.add_argument("official_dependencies", type=Path)
    parser.add_argument("variant_audit", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--official-resolutions", type=Path)
    args = parser.parse_args()
    log = args.official_dependencies.read_bytes()
    explicit = args.official_resolutions.read_bytes() if args.official_resolutions else None
    result = bindings(args.route, dependency_heads(log), json.loads(args.variant_audit.read_bytes()),
                      explicit_resolutions(explicit) if explicit else {})
    result["officialDependencyLogSha256"] = sha256(log).hexdigest()
    if explicit is not None:
        result["officialResolutionLogSha256"] = sha256(explicit).hexdigest()
    with args.output.open("x", encoding="utf-8") as output:
        json.dump(result, output, indent=2)
        output.write("\n")
    print(json.dumps({"route": result["route"], "statuses": result["statuses"]}, indent=2))


if __name__ == "__main__":
    main()
