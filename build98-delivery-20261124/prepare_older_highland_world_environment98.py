"""Extract the older Highland GND14 lighting table and authored world origin."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
import struct

from chump_read import parse_chump
from gnd_read import parse_gnd


MAP_KUID = "946830:100004:0"
GROUND_PIN = "a8d5ab843e0ed5c62f9781334625b93b7be18fcad3cf6c260a78db72ddd7db71"
CONFIG_PIN = "1d7f1d370e83b9363ca5e749166f1d23c920cec25bff973e00049f7750dcf0d7"
KEY_PIN = "e198366ee3e0542c6d0a585cffd577e39403e4d314b85120961acaed71da7173"


def prepare(directory):
    ground = directory / "mapfile.gnd"
    raw = ground.read_bytes()
    config_bytes = (directory / "config.chump").read_bytes()
    if (sha256(raw).hexdigest(), sha256(config_bytes).hexdigest()) != (GROUND_PIN, CONFIG_PIN):
        raise ValueError("Expected the exact older Highland ground and config")

    version, boards, _ = parse_gnd(ground)
    header = 8 + len(boards) * 20
    start = header + 28
    end = min(board.vertex_offset for board in boards) - 40
    if version != 14 or len(boards) != 18 or end - start != 7 * 104:
        raise ValueError("Unexpected older Highland lighting table extent")
    if struct.unpack_from("<7I", raw, header) != (0xffffffff, 1, 7, 8000, 0xffffffff, 0, 0):
        raise ValueError("Unexpected older Highland lighting table header")
    if sha256(raw[start:end]).hexdigest() != KEY_PIN:
        raise ValueError("Older Highland lighting bytes differ")

    config = parse_chump(config_bytes)
    kuid = config["kuid"]
    if f'{kuid["kuid"]}:{kuid["version"]}' != MAP_KUID:
        raise ValueError("Expected the older Highland map KUID")
    degrees, minutes, hemisphere = config["world-origin"]["latitude"]
    if hemisphere not in (-1, 1) or not 0 <= degrees <= 90 or not 0 <= minutes < 60:
        raise ValueError("Invalid authored latitude")
    words = [list(struct.unpack_from("<26I", raw, offset)) for offset in range(start, end, 104)]
    return dict(schema="older-highland-world-environment/1", mapKuid=MAP_KUID,
                groundSha256=GROUND_PIN, configSha256=CONFIG_PIN, offset=start, bytes=end - start,
                keysSha256=KEY_PIN, sourceLatitude=[degrees, minutes, hemisphere],
                latitude=(degrees + minutes / 60) * hemisphere, words=words)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("native_route", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    report = prepare(args.native_route)
    with args.output.open("x", encoding="utf-8", newline="\n") as output:
        json.dump(report, output, indent=2, allow_nan=False)
        output.write("\n")
