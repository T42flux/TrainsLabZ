"""Decode a Trainz 22 GND28 index with classic 10-metre ground partitions."""

import argparse
import hashlib
import json
import math
from pathlib import Path
import struct
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "TrainsLabZ/tools/research/scripts"))

from gnd_read import read_classic_vertices, read_texture_table, read_water


def read_partitions(source):
    index = (source / "mapfile.gnd").read_bytes()
    if index[:12] != b"GND\x1c\0\0\0\x02\0\0\0\0":
        raise ValueError("Expected the GND28 classic partition index header")
    count, = struct.unpack_from("<I", index, 12)
    if not 0 < count <= 4096:
        raise ValueError("Invalid GND28 partition count")
    cursor = 16
    sectors = set()
    partitions = []
    for _ in range(count):
        x, y, marker, grid = struct.unpack_from("<ii4sB", index, cursor)
        sector = (x, y)
        if marker != b"sceS" or grid != 4 or sector in sectors:
            raise ValueError(f"Unexpected or duplicate classic GND28 sector at {sector}")
        sectors.add(sector)
        palette_count, = struct.unpack_from("<I", index, cursor + 29)
        if not 0 <= palette_count <= 250:
            raise ValueError(f"Invalid index texture table at {sector}")
        palette_start = cursor + 33
        index_palette = set(struct.unpack_from("<II", index, palette_start + 8 * i)
                            for i in range(palette_count))
        cursor = palette_start + 8 * palette_count
        member = f"mapfile_{x}_{y}.gnd"
        raw = (source / member).read_bytes()
        if raw[:8] != struct.pack("<II", 28, 250):
            raise ValueError(f"Unexpected version or classic texture capacity in {member}")
        textures, water_offset = read_texture_table(raw, 4)
        water, vertex_offset = read_water(raw, water_offset)
        vertices, end = read_classic_vertices(raw, vertex_offset, 28)
        if raw[end:] != b"\0" * 4:
            raise ValueError(f"Unsupported trailing fields or vertex extent in {member}")
        heights = [vertex[3] for vertex in vertices]
        if len(heights) != 76 * 76 or not all(map(math.isfinite, heights)):
            raise ValueError(f"Invalid classic heights in {member}")
        partition_palette = {(row["kuid_low"], row["kuid_high"]) for row in textures if row["usage"]}
        if index_palette != partition_palette:
            raise ValueError(f"Index and partition texture identity sets differ in {member}")
        partitions.append({
            "sector": sector,
            "member": member,
            "sourceSha256": hashlib.sha256(raw).hexdigest(),
            "classicData": raw[4:end],
            "textureCount": palette_count,
            "waterCount": len(water),
            "heightWords": struct.pack(f"<{len(heights)}f", *heights),
            "heightRange": [min(heights), max(heights)],
        })
    if cursor >= len(index):
        raise ValueError("GND28 index has no global ground data after its sector descriptors")
    actual = {path.name for path in source.glob("mapfile_*.gnd")}
    if actual != {part["member"] for part in partitions}:
        raise ValueError("GND28 index differs from the set of supplied classic partitions")
    return index, cursor, partitions


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("receipt", type=Path)
    options = parser.parse_args()
    index, cursor, partitions = read_partitions(options.source)
    results = []
    for part in partitions:
        encoded = dict(part)
        for key in ("classicData", "heightWords"):
            data = encoded.pop(key)
            encoded[key + "Bytes"] = len(data)
            encoded[key + "Sha256"] = hashlib.sha256(data).hexdigest()
        results.append(encoded)
    receipt = {
        "indexSha256": hashlib.sha256(index).hexdigest(),
        "globalGroundDataOffset": cursor,
        "globalGroundDataSha256": hashlib.sha256(index[cursor:]).hexdigest(),
        "partitions": results,
    }
    with options.receipt.open("x", encoding="utf-8") as output:
        json.dump(receipt, output, indent=2)
        output.write("\n")
    print(f"Read {len(results)} classic terrain partitions with {len(results) * 76 * 76} height words")


if __name__ == "__main__":
    main()
