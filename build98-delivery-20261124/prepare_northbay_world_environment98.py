"""Read Northbay's TS10 GND lighting words and original CHUMP world origin."""

import argparse
from hashlib import sha256
import json
import math
from pathlib import Path
import struct

from import_local_kuid98 import parse_chump
from gnd_read import parse_gnd


GND = "557dcfd4e957fd5f9bffeb43f5762f5dda9457df9fbce670ba1826d4bfc0029a"
CONFIG = "305de46e36df795a84a8fb26c6750b610bca0a1e618a731cf8438a5428387972"


def prepare(directory):
    ground = directory / "mapfile.gnd"
    raw = ground.read_bytes()
    cfg = (directory / "config.chump").read_bytes()
    if sha256(raw).hexdigest() != GND or sha256(cfg).hexdigest() != CONFIG:
        raise ValueError("Expected the original Northbay TS10 ground and map config")
    version, boards, _ = parse_gnd(ground)
    start = 8 + len(boards) * 20
    first_board = min(board.vertex_offset for board in boards)
    if (version, len(boards), start, first_board) != (13, 30, 608, 1412):
        raise ValueError("Unexpected original Northbay PC GND framing")
    count, _, sentinel, _ = struct.unpack_from("<4I", raw, start)
    offset, row_size = start + 20, 104
    if count != 7 or sentinel != 0xffffffff or offset + count * row_size != first_board - 56:
        raise ValueError("Original diurnal words do not end at the Northbay water block")
    words = []
    for index in range(count):
        address = offset + index * row_size
        components = struct.unpack_from("<26f", raw, address)
        if (any(not math.isfinite(value) or not 0 <= value <= 1 for value in components) or
                any(components[alpha] != 1 for alpha in (4, 8, 17, 21, 25))):
            raise ValueError("Northbay key does not match the original 26-float layout")
        words.append(list(struct.unpack_from("<26I", raw, address)))
    if len({row[0] for row in words}) != count:
        raise ValueError("Original Northbay phases are not distinct")
    degrees, minutes, direction = parse_chump(cfg)["world-origin"]["latitude"]
    if direction not in (-1.0, 1.0) or not 0 <= degrees < 90 or not 0 <= minutes < 60:
        raise ValueError("Invalid authored Northbay latitude")
    keys = raw[offset:offset + count * row_size]
    if b"".join(struct.pack("<26I", *row) for row in words) != keys:
        raise ValueError("Decoded Northbay lighting words differ from the original")
    return dict(schema="northbay-world-environment/1", map="northbay-county-ts10",
                groundSha256=GND, configSha256=CONFIG, offset=offset, bytes=len(keys),
                keysSha256=sha256(keys).hexdigest(), latitude=(degrees + minutes / 60) * direction,
                sourceLatitude=[degrees, minutes, direction], words=words)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("native_route", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    with args.output.open("x", encoding="utf-8", newline="\n") as output:
        json.dump(prepare(args.native_route), output, indent=2, allow_nan=False)
        output.write("\n")
