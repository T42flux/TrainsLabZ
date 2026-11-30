"""Project classic partitioned terrain and its authored tiles into editable GND14."""

import argparse
from collections import Counter
from hashlib import sha256
import json
from pathlib import Path
import struct

from read_partitioned_classic_ground98 import read_partitions
from prepare_classic_route_ground98 import decode_board
from gnd_read import read_texture_table


MAP_ENTRY = struct.Struct("<iI")
GROUND_ENTRY = struct.Struct("<ii4sII")
TILE_BYTES = 64 * 64 * 2
TILE_TABLE = struct.Struct("<9I")


def read_map_tiles(raw, sectors):
    # The single-row source has one map-file directory key per sector X.
    # A different layout needs its own verified coordinate mapping.
    if not raw.startswith(b"\x05") or len(raw) < 5 or any(y != 0 for _, y in sectors):
        raise ValueError("Expected a version-5 map from a single row of classic sectors")
    count, = struct.unpack_from("<I", raw, 1)
    cursor = 5 + count * MAP_ENTRY.size
    if count != len(sectors) or cursor > len(raw):
        raise ValueError("Minimap directory does not cover the ground index")

    tiles = {}
    for i in range(count):
        x, address = MAP_ENTRY.unpack_from(raw, 5 + i * MAP_ENTRY.size)
        sector = x, 0
        end = cursor + TILE_TABLE.size + 10 * TILE_BYTES
        if address != cursor or end > len(raw) or sector not in sectors or sector in tiles:
            raise ValueError(f"Unexpected minimap directory entry for sector {sector}")
        offsets = TILE_TABLE.unpack_from(raw, cursor)
        first = cursor + TILE_TABLE.size
        if offsets != tuple(first + i * TILE_BYTES for i in range(TILE_TABLE.size // 4)):
            raise ValueError(f"Invalid authored minimap tile offsets in sector {sector}")
        image = raw[first:first + TILE_BYTES]
        if any(raw[offset:offset + TILE_BYTES] != image for offset in offsets[1:-1]):
            raise ValueError(f"The source has distinct minimap variants in sector {sector}")
        tiles[sector] = image
        cursor = end
    if cursor != len(raw):
        raise ValueError("Unconsumed data after the original minimap directory")
    return tiles


def edit_palette_usage(raw, sector):
    board = decode_board(*sector, raw)
    table, end = read_texture_table(raw, 0)
    references = Counter(slot for layers in board.paint for slot, _, _ in layers)
    projected = bytearray(raw)
    changes = []
    offset = 4
    for slot, material in enumerate(table):
        previous, count = material["usage"], references[slot]
        if previous not in (0, 1) or bool(previous) != bool(count):
            raise ValueError(f"Invalid occupied material in sector {sector}, slot {slot}")
        if previous != count:
            struct.pack_into("<f", projected, offset, count)
            changes.append({"offset": offset, "references": count})
        offset += 12 if previous else 4
    if offset != end:
        raise ValueError(f"The source palette extent differs in sector {sector}")
    return bytes(projected), changes


def project(source):
    index, global_offset, boards = read_partitions(source)
    if not index[:12] == b"GND\x1c\0\0\0\x02\0\0\0\0":
        raise ValueError("Not a version-28 classic ground index")
    map_file = (source / "mapfile.map").read_bytes()
    tiles = read_map_tiles(map_file, {board["sector"] for board in boards})
    directory = bytearray(b"GND\x0e" + struct.pack("<I", len(boards)))
    payload = bytearray()
    cursor = len(directory) + len(boards) * GROUND_ENTRY.size
    provenance = []
    for board in boards:
        sector = board["sector"]
        data, changes = edit_palette_usage(board["classicData"], sector)
        tile = tiles[sector]
        trailer = cursor + len(data)
        directory.extend(GROUND_ENTRY.pack(*sector, b"sceS", cursor, trailer))
        payload.extend(data)
        payload.extend(tile)
        provenance.append({
            "sector": sector, "sourcePartition": board["member"], "sourceSha256": board["sourceSha256"],
            "classicBytes": len(data), "classicSha256": sha256(data).hexdigest(),
            "sourceClassicSha256": sha256(board["classicData"]).hexdigest(), "paletteUsageChanges": changes,
            "heightWordsSha256": sha256(board["heightWords"]).hexdigest(),
            "tileSha256": sha256(tile).hexdigest(), "outputOffset": cursor, "tileOffset": trailer,
        })
        cursor = trailer + TILE_BYTES
    output = bytes(directory + payload)
    if cursor != len(output):
        raise ValueError("The projected GND directory differs from its board extents")
    return output, {
        "schema": "trainzlab-classic-surveyor-ground-projection/1",
        "sourceIndexSha256": sha256(index).hexdigest(), "sourceTileMapSha256": sha256(map_file).hexdigest(),
        "sourceIndexGlobalSha256": sha256(index[global_offset:]).hexdigest(),
        "outputSha256": sha256(output).hexdigest(), "sectors": provenance,
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("ground", type=Path)
    parser.add_argument("receipt", type=Path)
    args = parser.parse_args()
    data, receipt = project(args.source)
    with args.ground.open("xb") as output:
        output.write(data)
    with args.receipt.open("x", encoding="utf-8") as output:
        json.dump(receipt, output, indent=2)
        output.write("\n")


if __name__ == "__main__":
    main()
