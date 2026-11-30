"""Project authored version-4 layer tables into TrainzLab's editable layer banks."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
import struct
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "TrainsLabZ/tools/research/scripts"))
from chump_read import parse_chump


UINT = struct.Struct("<I")


def project_bank(raw, bank):
    if bank not in (1, 2) or len(raw) < 5 or UINT.unpack_from(raw)[0] != 4:
        raise ValueError("Expected an authored version-4 route or session layer bank")
    projected = bytearray(UINT.pack(2))
    at = 4
    visibility = []
    if bank == 2:
        count = raw[at]
        if count > 64 or len(raw) < at + 2 + 2 * count:
            raise ValueError("Invalid authored route visibility override extent")
        visibility = list(struct.iter_unpack("<BB", raw[at + 1:at + 1 + 2 * count]))
        if len({slot for slot, _ in visibility}) != count or any(slot >= 64 or flags & ~4 for slot, flags in visibility):
            raise ValueError("Unsupported authored route visibility override")
        projected.extend(raw[at:at + 1 + 2 * count])
        at += 1 + 2 * count
    rows = raw[at]
    at += 1
    if not 0 < rows <= 64:
        raise ValueError("Expected at least one authored layer in the selected bank")
    projected.append(rows)
    slots = set()
    details = []
    for _ in range(rows):
        if at + 10 > len(raw):
            raise ValueError("Truncated authored layer row")
        slot = raw[at]
        length = UINT.unpack_from(raw, at + 1)[0]
        name_at = at + 5
        flags_at = name_at + length
        end = flags_at + 5
        if (not (0 <= slot < 64 if bank == 1 else 128 <= slot < 192) or slot in slots or
                not 0 < length <= 1024 * 1024 or end > len(raw)):
            raise ValueError(f"Invalid authored layer row for slot {slot}")
        name = raw[name_at:flags_at]
        if name[-1] != 0 or b"\0" in name[:-1]:
            raise ValueError(f"Invalid authored layer name in slot {slot}")
        # The portable editor reads the slot, name and flags. Retain the
        # modern extension verbatim in the receipt and preserve the source
        # member. Its bytes never become portable editor flags.
        details.append({"slot": slot, "name": name[:-1].decode("utf-8"), "nameBytes": name.hex(),
                        "flags": raw[flags_at], "sourceExtension": raw[flags_at + 1:end].hex()})
        projected.extend(raw[at:flags_at + 1])
        at = end
        slots.add(slot)
    if at != len(raw):
        raise ValueError("Unconsumed authored layer bank bytes")
    return bytes(projected), {"rows": details, "visibility": visibility,
                              "sourceSha256": sha256(raw).hexdigest(), "projectedSha256": sha256(projected).hexdigest()}


def project(route, session):
    route_config = parse_chump((route / "config.chump").read_bytes())
    session_config = parse_chump((session / "config.chump").read_bytes())
    if (route_config["kind"], session_config["kind"]) != ("map", "profile") or route_config["kuid"] != session_config["map-kuid"]:
        raise ValueError("The authored profile belongs to a different route")
    route_bytes, route_bank = project_bank((route / "mapfile.lyr").read_bytes(), 1)
    session_bytes, session_bank = project_bank((session / "profile.lyr").read_bytes(), 2)
    route_slots = {row["slot"] for row in route_bank["rows"]}
    if any(slot not in route_slots for slot, _ in session_bank["visibility"]):
        raise ValueError("A profile override refers to an absent route layer")
    return route_bytes, session_bytes, {
        "schema": "trainzlab-partitioned-surveyor-layers/1", "route": route_config["kuid"],
        "profile": session_config["kuid"], "routeLayerBank": route_bank, "sessionLayerBank": session_bank,
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("route", type=Path)
    parser.add_argument("session", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    route, session, receipt = project(args.route, args.session)
    args.output.mkdir()
    for name, data in (("mapfile.lyr", route), ("profile.lyr", session)):
        with (args.output / name).open("xb") as stream:
            stream.write(data)
    with (args.output / "projection.json").open("x", encoding="utf-8") as stream:
        json.dump(receipt, stream, indent=2, ensure_ascii=False)
        stream.write("\n")


if __name__ == "__main__":
    main()
