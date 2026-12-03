"""Build FT2E block images and compute the RGBA oracle from the authored base mip."""

import hashlib
import json
from pathlib import Path
import random
import struct
import sys

DELIVERY = Path(__file__).resolve().parent
sys.path.insert(0, str(DELIVERY.parent / "TrainsLabZ" / "tools" / "content"))
from pc_baked_texture98 import decode_bc3, decode_pc_baked_texture
from texture_decode import decode_dxt1


def packed_codes(codes, bits):
    return sum(value << (bits * index) for index, value in enumerate(codes))


def block(codec, first, second, alpha_first, alpha_second, phase):
    colors = tuple((i + phase) % 4 for i in range(16))
    rgb = struct.pack("<HHI", first, second, packed_codes(colors, 2))
    if codec == b"1txd":
        return rgb
    alpha = tuple((i * 3 + phase) % 8 for i in range(16))
    return bytes((alpha_first, alpha_second)) + packed_codes(alpha, 3).to_bytes(6, "little") + rgb


def texture(codec, width, height, seed, endpoints, flag=1):
    rng = random.Random(seed)
    levels = max(width, height).bit_length()
    payload = []
    for level in range(levels):
        w = max(1, width >> level)
        h = max(1, height >> level)
        count = ((w + 3) // 4) * ((h + 3) // 4)
        mip = b"".join(block(codec, *(
            endpoints[index] if level == 0 and index < len(endpoints)
            else (rng.randrange(65536), rng.randrange(65536), rng.randrange(256), rng.randrange(256))
        ), index + level) for index in range(count))
        payload.append(mip)
    header = b"FT2E" + struct.pack("<III", 8, width, height)
    header += bytes((0, levels, 1 if codec == b"1txd" else 3, 0, 1, 3, 3, 1))
    header += struct.pack("<I", flag) + codec + bytes((193, 87, 52, 201))
    length_table = struct.pack(f"<{levels}I", *map(len, payload))
    # The table lists the base first. The blocks in the file begin with the smallest mip.
    return header + length_table + b"".join(reversed(payload)), payload[0]


def replace(raw, offset, replacement):
    return raw[:offset] + replacement + raw[offset + len(replacement):]


def sha(data):
    return hashlib.sha256(data).hexdigest()


def create(out):
    out.mkdir()
    positives = out / "positive"
    refusals = out / "refusal"
    positives.mkdir()
    refusals.mkdir()
    specs = [
        ("bc1-wide", b"1txd", 8, 4, [(0xE67D, 0x2791, 0, 0), (0x2683, 0xBC78, 0, 0)], 1),
        ("bc1-narrow", b"1txd", 2, 8, [(0x57CC, 0x57CC, 0, 0), (0x1E21, 0xF8CE, 0, 0)], 0),
        ("bc1-tall-limit", b"1txd", 1, 4096, [(0x1893, 0xABB5, 0, 0)], 1),
        ("bc1-one", b"1txd", 1, 1, [(0x1893, 0xABB5, 0, 0)], 0),
        ("bc3-wide", b"5txd", 8, 4, [(0x75BA, 0xD543, 235, 3), (0x8FFC, 0x37E5, 27, 203)], 1),
        ("bc3-thin", b"5txd", 8, 2, [(0x57CC, 0x57CC, 161, 161), (0x2683, 0xBC78, 255, 0)], 0),
        ("bc3-color-oracle", b"5txd", 128, 128, [], 1),
    ]
    fixture = {"positive": {}, "refusal": {}}
    for seed, (name, codec, width, height, endpoints, flag) in enumerate(specs, start=4721):
        file = name + ".texture"
        data, base_blocks = texture(codec, width, height, seed, endpoints, flag)
        if codec == b"5txd":
            image = decode_bc3(width, height, base_blocks)
        else:
            image = decode_dxt1({"width": width, "height": height, "mips": [base_blocks]})
        rgba = image.tobytes()
        alpha = image[:, :, 3]
        (positives / file).write_bytes(data)
        fixture["positive"][file] = {
            "width": width, "height": height, "sourceSha256": sha(data), "rgbaSha256": sha(rgba),
            "transparent": int((alpha == 0).sum()), "partial": int(((alpha != 0) & (alpha != 255)).sum()),
            "opaque": int((alpha == 255).sum()),
        }

    reference = (positives / "bc3-wide.texture").read_bytes()
    negatives = {
        "legacy-magic": (replace(reference, 0, b"FT0E"), "version or codec"),
        "version": (replace(reference, 4, struct.pack("<I", 9)), "version or codec"),
        "codec-dxt3": (replace(reference, 28, b"3txd"), "version or codec"),
        "zero-width": (replace(reference, 8, struct.pack("<I", 0)), "dimensions"),
        "odd-height": (replace(reference, 12, struct.pack("<I", 3)), "dimensions"),
        "over-limit": (replace(reference, 8, struct.pack("<I", 8192)), "dimensions"),
        "overflow-width": (replace(reference, 8, struct.pack("<I", 0xFFFFFFFF)), "dimensions"),
        "mip-count": (replace(reference, 17, b"\xff"), "mip or header mode"),
        "truncated-table": (reference[:42], "mip length table"),
        "mode": (replace(reference, 18, b"\x01"), "mip or header mode"),
        "alternate-mode": (replace(reference, 19, b"\x01"), "mip or header mode"),
        "flag": (replace(reference, 24, struct.pack("<I", 2)), "mip or header mode"),
        "top-length": (replace(reference, 36, struct.pack("<I", 0xFFFFFFFF)), "mip 0 extent"),
        "later-length": (replace(reference, 40, struct.pack("<I", 15)), "mip 1 extent"),
        "missing-last-byte": (reference[:-1], "mip 3 extent"),
        "tail": (reference + b"\0", "texture tail"),
    }
    for label, (data, diagnostic) in negatives.items():
        file = label + ".texture"
        try:
            decode_pc_baked_texture(data)
        except ValueError as error:
            if diagnostic not in str(error):
                raise
        else:
            raise ValueError("Host accepted purported refusal " + label)
        (refusals / file).write_bytes(data)
        fixture["refusal"][file] = diagnostic

    ground = out / "owners" / "ground"
    ground.mkdir(parents=True)
    (ground / "config.txt").write_text(
        'kuid <kuid2:8123456:196446:2>\nkind groundtexture\nusername "Authored Baked Sand"\n'
        'texture "sand.texture"\n', encoding="utf-8")
    (ground / "sand.texture").write_bytes((positives / "bc1-wide.texture").read_bytes())

    scenery = out / "owners" / "scenery"
    (scenery / "parts" / "colors").mkdir(parents=True)
    owner = next((DELIVERY / "raw-static-scenery-fixture98-r2" / "loose-chump").glob("*/*/parts/asym.im"))
    (scenery / "parts" / "asym.im").write_bytes(owner.read_bytes())
    (scenery / "config.txt").write_text(
        'kuid <kuid2:8123456:196445:2>\nkind scenery\nusername "Authored Baked Facets"\n'
        'asset-filename "parts/asym"\n', encoding="utf-8")
    (scenery / "parts" / "colors" / "copper.texture").write_bytes((positives / "bc3-wide.texture").read_bytes())
    (scenery / "parts" / "colors" / "teal.texture").write_bytes((positives / "bc1-narrow.texture").read_bytes())
    fixture["ground"] = ["bc1-wide.texture"]
    fixture["scenery"] = ["bc3-wide.texture", "bc1-narrow.texture"]
    (out / "fixture.json").write_text(json.dumps(fixture, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    create(Path(sys.argv[1]).resolve())
