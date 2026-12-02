"""Prepare render terrain and source paint/water from an extracted Classic route."""

import argparse
from collections import Counter
from dataclasses import dataclass
from hashlib import sha256
import json
import math
from pathlib import Path
import struct
import sys

from read_partitioned_classic_ground98 import read_partitions
from classic_legacy_ground98 import HEADER as GND11, read_layout as legacy_layout

TOOLS = Path(__file__).resolve().parents[1] / "TrainsLabZ/tools"
sys.path.insert(0, str(TOOLS / "content"))
from export_scene import GRID, USABLE, COL_OFF, build_terrain, validate_seams
from gnd_read import parse_gnd, read_texture_table, read_water
from chump_read import decode_kuid


@dataclass(frozen=True)
class Board:
    origin_h: int
    origin_v: int
    heights: list
    water: list
    palette: tuple
    paint: list
    height_words: bytes
    water_words: bytes


def decode_board(h, v, classic, *, packed_normals=False):
    table, water_start = read_texture_table(classic, 0)
    water, position = read_water(classic, water_start)
    if not 0 < len(table) <= 250 or len(water) > 1296:
        raise ValueError(f"Unsupported Classic palette or water extent at {(h, v)}")
    palette = tuple(
        decode_kuid(struct.pack("<II", row["kuid_high"], row["kuid_low"])) if row["usage"] else None
        for row in table
    )
    raw_water = classic[water_start:position]
    heights, height_words, paint = [], bytearray(), []
    for _ in range(GRID * GRID):
        opcode = classic[position]
        if opcode in (0xFD, 0xFE):
            slot, rotation = struct.unpack_from("<BB", classic, position + 1)
            layers = [(slot, 255, rotation)]
            position += 3
        else:
            layers = []
            while classic[position] != 0xFF:
                if len(layers) == 3:
                    raise ValueError(f"Unsupported Classic paint layer count at {(h, v)}")
                layers.append(struct.unpack_from("<BBB", classic, position))
                position += 3
            position += 1
        if (not layers or not any(weight for _, weight, _ in layers) or
                any(slot >= len(palette) or palette[slot] is None for slot, _, _ in layers)):
            raise ValueError(f"Invalid Classic paint references at {(h, v)}")
        height_word = b"\0" * 4 if opcode == 0xFE else classic[position:position + 4]
        position += 0 if opcode == 0xFE else (7 if packed_normals else 4)
        height, = struct.unpack("<f", height_word)
        if not math.isfinite(height):
            raise ValueError(f"Nonfinite Classic ground height at {(h, v)}")
        height_words.extend(height_word)
        heights.append(height)
        paint.append(layers)
    if position != len(classic):
        raise ValueError(f"Unexpected trailing Classic board data at {(h, v)}")
    return Board(h, v, heights, water, palette, paint, bytes(height_words), raw_water)


def legacy_boards(raw):
    layout = legacy_layout(raw)
    palette = raw[layout.palette_start:layout.palette_end]
    count, = struct.unpack_from("<I", palette)
    if not 1 <= count <= 250:
        raise ValueError("Invalid GND11 shared palette size")
    try:
        _, end = read_texture_table(palette, 0)
        if end != len(palette):
            raise ValueError("Invalid GND11 shared palette extent")
        return [decode_board(h, v, palette + raw[start:end], packed_normals=True)
                for h, v, start, end in layout.boards]
    except (IndexError, struct.error) as error:
        raise ValueError("Truncated GND11 palette or board data") from error


def source_boards(source):
    path = source / "mapfile.gnd"
    raw = path.read_bytes()
    source_hash = sha256(raw).hexdigest()
    provenance = {"mapfile.gnd": source_hash}
    if raw.startswith(GND11):
        boards = legacy_boards(raw)
    elif raw[:4] == b"GND\x1c":
        index, _, partitions = read_partitions(source)
        if raw != index:
            raise ValueError("Partitioned ground index changed during preparation")
        boards = []
        for part in partitions:
            board = decode_board(*part["sector"], part["classicData"])
            if board.height_words != part["heightWords"]:
                raise ValueError("Independent partition height readback differs")
            boards.append(board)
            provenance[part["member"]] = part["sourceSha256"]
    elif raw[:4] in (b"GND\x0d", b"GND\x0e"):
        _, sections, metadata = parse_gnd(path)
        if raw != path.read_bytes():
            raise ValueError("Monolithic ground source changed during preparation")
        boards = []
        for section, member in zip(sections, metadata["sections"], strict=True):
            if member["bytesConsumed"] != member["bytesToMinimap"]:
                raise ValueError("Monolithic ground vertex extent differs")
            board = decode_board(section.origin_h, section.origin_v,
                                 raw[section.vertex_offset:section.minimap_offset])
            if board.height_words != struct.pack(f"<{GRID * GRID}f", *section.heights):
                raise ValueError("Independent monolithic height readback differs")
            boards.append(board)
    else:
        raise ValueError("Expected a Classic GND11, GND13, GND14 or GND28 source")
    if not boards or len({(board.origin_h, board.origin_v) for board in boards}) != len(boards):
        raise ValueError("Empty Classic source or duplicate board coordinates")
    return raw[3], boards, provenance


def prepare(source):
    version, boards, provenance = source_boards(source)
    vertices, indices, sections, _, _ = build_terrain(boards, version)
    terrain = struct.pack(f"<{len(vertices)}f", *vertices) + struct.pack(f"<{len(indices)}I", *indices)
    seams, max_seam_error = validate_seams(boards)
    layers = bytearray()
    water = bytearray()
    resources = Counter()
    for board, section in zip(boards, sections, strict=True):
        section.update(heightWordsSha256=sha256(board.height_words).hexdigest(),
                       sourceWaterOffset=len(water), sourceWaterBytes=len(board.water_words))
        water.extend(board.water_words)
        # Every layer keeps the original KUID words, weight and rotation.
        # Texture admission can then bind missing and resolved revisions explicitly.
        section["sourcePaintOffset"] = len(layers)
        for y in range(COL_OFF, COL_OFF + USABLE):
            for x in range(COL_OFF, COL_OFF + USABLE):
                row = board.paint[y * GRID + x]
                layers.append(len(row))
                for slot, weight, rotation in row:
                    user, content, revision = key = board.palette[slot]
                    resources[key] += 1
                    packed_user = (revision << 25) | (user & 0x1FFFFFF)
                    layers.extend(struct.pack("<IIBB", content, packed_user, weight, rotation))
        section["sourcePaintBytes"] = len(layers) - section["sourcePaintOffset"]
    payloads = {"terrain.bin": terrain, "source_ground_paint.bin": layers, "source_ground_water.bin": water}
    receipt = {
        "schema": "trainzlab-classic-route-ground/1",
        "sourceVersion": version,
        "sourceHashes": provenance,
        "sections": sections,
        "vertexCount": len(vertices) // 9,
        "indexCount": len(indices),
        "adjacentBoardSeams": seams,
        "maxSharedHeightDifference": max_seam_error,
        "paintResources": {":".join(map(str, key)): count for key, count in sorted(resources.items())},
        "members": {name: {"bytes": len(data), "sha256": sha256(data).hexdigest()}
                    for name, data in payloads.items()},
    }
    return receipt, payloads


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    receipt, payloads = prepare(args.source)
    args.output.mkdir()
    for name, data in payloads.items():
        (args.output / name).write_bytes(data)
    (args.output / "receipt.json").write_text(json.dumps(receipt, indent=2) + "\n", encoding="utf-8")
    print(f"Prepared {len(receipt['sections'])} Classic boards, {receipt['vertexCount']} render vertices "
          f"and {len(receipt['paintResources'])} paint resources.")


if __name__ == "__main__":
    main()
