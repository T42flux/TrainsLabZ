"""Prepare the managed native graph and terrain height bank for an extracted PC route."""

import argparse
from hashlib import sha256
import json
import math
from pathlib import Path
import struct

from normalize_local_route_track98 import normalize_track
from gnd_read import parse_gnd
from classic_legacy_ground98 import HEADER as GND11


def native_inputs(source, *, map_track=None):
    track_path = source / "mapfile.trk"
    track_source = track_path.read_bytes()
    track, counts = normalize_track(track_source) if map_track is None else map_track
    track_hash = sha256(track).hexdigest()

    ground_path = source / "mapfile.gnd"
    ground = ground_path.read_bytes()
    ground_hash = sha256(ground).hexdigest()
    if ground.startswith(GND11):
        from prepare_classic_route_ground98 import legacy_boards

        ground_version, sections = ground[3], legacy_boards(ground)
    else:
        ground_version, sections, meta = parse_gnd(ground_path)
        if (ground_version not in (13, 14) or not sections or
                ground_hash != sha256(ground_path.read_bytes()).hexdigest() or
                len(sections) != len(meta["sections"]) or
                any(row["bytesConsumed"] != row["bytesToMinimap"] for row in meta["sections"])):
            raise ValueError("Expected a complete unchanged GND13/14 Classic terrain bank")
    terrain = bytearray(b"NTH1" + struct.pack("<I", 1) + bytes.fromhex(ground_hash) +
                        bytes.fromhex(track_hash) + struct.pack("<I", len(sections)))
    sectors = set()
    for section in sections:
        sector = section.origin_h, section.origin_v
        if (sector in sectors or any(not -32768 <= axis <= 32767 for axis in sector)
                or len(section.heights) != 5776 or not all(map(math.isfinite, section.heights))):
            raise ValueError(f"Invalid GND board or height bank at {sector}")
        sectors.add(sector)
        terrain.extend(struct.pack("<hh5776f", *sector, *section.heights))

    route_descriptor = dict(version=1, file="authored_route.trk", sha256=track_hash,
                            sourceSha256=sha256(track_source).hexdigest(), links=counts["links"],
                            knots=counts["knots"], originalSource=str(track_path.absolute()),
                            conversion={key: counts[key] for key in ("legacyStretches", "legacyBridges", "bridgeChildren")})
    terrain_descriptor = dict(version=1, file="authored_terrain.bin", sha256=sha256(terrain).hexdigest(),
                              sourceSha256=ground_hash, routeSha256=track_hash, sourceVersion=ground_version,
                              boards=len(sections), originalSource=str(ground_path.absolute()))
    return ((route_descriptor, track), (terrain_descriptor, terrain))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("destination", type=Path)
    args = parser.parse_args()
    if any(".tzarc" in item.lower() for item in args.source.parts) or not args.source.is_dir():
        parser.error("Supply compatible extracted source banks")
    outputs = native_inputs(args.source)
    args.destination.mkdir()
    for descriptor, payload in outputs:
        path = args.destination / descriptor["file"]
        path.write_bytes(payload)
        path.with_suffix(".json").write_text(json.dumps(descriptor, indent=2) + "\n", encoding="utf-8")
    print(json.dumps([descriptor for descriptor, _ in outputs], indent=2))


if __name__ == "__main__":
    main()
