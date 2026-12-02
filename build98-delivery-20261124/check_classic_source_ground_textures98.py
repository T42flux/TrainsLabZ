"""Author Classic ground texture inputs and record the unmodified host converter's output."""

import argparse
import hashlib
import json
from pathlib import Path
import struct

from PIL import Image
from import_local_kuid98 import package_sources, source_folder


USER = 8123456
REVISION = 2


def field(name, kind, value):
    raw_name = name.encode("utf-8") + b"\0"
    body = bytes([len(raw_name)]) + raw_name + bytes([kind]) + value
    return struct.pack("<I", len(body)) + body


def envelope(body):
    return struct.pack("<4sIII", b"ACS$", 1, 0, len(body)) + body


def native_text(name, value):
    return field(name, 3, value.encode("utf-8") + b"\0")


def native_key(name, content, revision=REVISION):
    return field(name, 13, struct.pack("<II", USER | (revision << 25), content))


def name(content):
    return f"Authored ground {content}"


def text_config(content, payload):
    return (f'// Independently authored test material\nkuid <kuid2:{USER}:{content}:{REVISION}>\n'
            f'kind "groundtexture"\nusername "{name(content)}"\n{payload}')


def binary_config(content, payload):
    return envelope(native_key("kuid", content) + native_text("kind", "groundtexture") +
                    native_text("username", name(content)) + payload)


def pixels(path, extent, *, rgba=True, seed=0, rle=False):
    width, height = extent
    value = Image.new("RGBA" if rgba else "RGB", extent)
    for y in range(height):
        for x in range(width):
            rgb = ((13 + 7*x + 23*y + seed) % 256, (41 + 17*x + 3*y) % 256, (86 + 11*x + 13*y + seed) % 256)
            value.putpixel((x, y), rgb + ((69*x + 31*y) % 256,) if rgba else rgb)
    value.save(path, compression="tga_rle" if rle else None)


def coded_member(data, mode):
    if mode is None:
        return b"\0" + data
    # Independently author the LZSS control-word stream, including an overlapping back-reference.
    result = bytearray([mode << 4 | 1])
    flag_word = 0
    flag_count = 32
    flag_offset = 0

    def flag(value):
        nonlocal flag_count, flag_offset, flag_word
        if flag_count == 32:
            flag_count = 0
            flag_word = 0
            flag_offset = len(result)
            result.extend(bytes(4))
        flag_word |= value << flag_count
        struct.pack_into("<I", result, flag_offset, flag_word)
        flag_count += 1

    position = 0
    while position < len(data):
        size = 1
        while position and position + size < len(data) and data[position + size] == data[position] and size < 17:
            size += 1
        if position and size >= 3 and data[position - 1] == data[position]:
            flag(1)
            length = size - 3
            if mode == 0:
                code = min(length, 7)
                for bit in range(3):
                    flag((code >> bit) & 1)
                if code == 7:
                    result.append(length)
                result.append(1)
            else:
                distance_bits = 12 if mode == 1 else 14
                limit = (1 << (16 - distance_bits)) - 1
                code = min(length, limit)
                result.extend(struct.pack("<H", (code << distance_bits) | 1))
                if code == limit:
                    result.append(length)
        else:
            flag(0)
            size = min(4, len(data) - position) if mode != 0 else 1
            if mode != 0:
                if size >= 3:
                    flag(1)
                    result.append(size - 3)
                else:
                    flag(0)
                    size = 1
            result.extend(data[position:position + size])
        position += size
    return bytes(result)


def archive(source, mode, *, wrong=False):
    def files(folder):
        return b"".join(field(path.name, 0, files(path)) if path.is_dir() else
                        field(path.name, 4, struct.pack("<I", len(data)) + coded_member(data, mode))
                        for path in sorted(folder.iterdir()) if path.name != "config.chump"
                        for data in [b"" if path.is_dir() else path.read_bytes()])

    owners = []
    for config in sorted(source.rglob("config.chump")):
        _, _, content, _ = config.parent.name.split()
        owner = (config.read_bytes()[16:] + native_text("compression", "LZSS") +
                 native_text("dsid", f"{USER}:{content}") + field("files", 0, files(config.parent)))
        owners.append(field(f"kuid2:{USER}:{int(content) + int(wrong)}:{REVISION}", 0, owner))
    return envelope(field("assets", 0, b"".join(owners)))


def create(root, stock_assets):
    root.mkdir()

    def asset(family, content, config, revision=REVISION):
        folder = root / family / source_folder((USER, content, revision))
        folder.mkdir(parents=True)
        filename = "config.chump" if config.startswith(b"ACS$") else "config.txt"
        (folder / filename).write_bytes(config)
        return folder

    explicit = asset("loose", 194101, text_config(194101, 'texture "RAW.PNG"\n').encode())
    pixels(explicit / "raw.png", (31, 19), seed=8)
    (explicit / "notes.txt").write_bytes(b"Original author notes\x00\xff")

    authored = asset("loose", 194102, text_config(194102,
        'asset-filename "selected"\noptional-kuid-table { future <kuid2:8123456:194999:2> }\n').encode("utf-16"))
    (authored / "selected.texture.txt").write_text('Primary="content\\base.tga"\nTile=st\n', encoding="utf-8-sig")
    (authored / "ignored.texture.txt").write_text("Primary=artist.png\n", encoding="utf-8")
    (authored / "content").mkdir()
    pixels(authored / "content" / "base.tga", (37, 21), seed=20, rle=True)

    fallback = asset("loose", 194103, text_config(194103, "").encode())
    (fallback / "only.texture.txt").write_text("Primary=color.bmp\nAlpha=mask.bmp\n", encoding="utf-8")
    pixels(fallback / "color.bmp", (29, 43), rgba=False, seed=18)
    pixels(fallback / "mask.bmp", (29, 43), rgba=False, seed=73)

    chosen = field("texture-variants", 0, field("0", 0, native_text("diffuse-texture", "maps/wet.texture")))
    variant = asset("archive-owners", 194104, binary_config(194104, chosen +
        field("kuid-table", 0, native_key("shared", 194105, revision=0))))
    (variant / "maps").mkdir()
    (variant / "maps" / "wet.texture.txt").write_bytes(b"Primary=../color.tga\r\nAlpha=interleaved.png\r\n")
    pixels(variant / "color.tga", (68, 25), rgba=False, seed=19)
    pixels(variant / "maps" / "interleaved.png", (68, 25), seed=42)
    (variant / "state.bin").write_bytes(bytes(range(40)) + bytes(70) + bytes(range(90, 130)))

    dependency = asset("archive-owners", 194105, binary_config(194105, native_text("texture", "plain.png")))
    palette = Image.new("P", (11, 15))
    palette.putpalette([v for n in range(256) for v in (n, 255-n, (2*n) % 256)])
    palette.putdata([(y * 11 + x) % 127 for y in range(15) for x in range(11)])
    palette.save(dependency / "plain.png", transparency=42)

    base_config = text_config(194106, 'texture "boundary.png"\noptional-kuid-table { absent <kuid:8123456:194997> }\n')
    base_config = base_config.replace("<kuid2:8123456:194106:2>", "<kuid:8123456:194106>")
    base = asset("loose", 194106, base_config.encode(), revision=0)
    pixels(base / "boundary.png", (4096, 2), seed=57)

    for filename, mode in (("authored.cdp", None), ("authored-mode0.cdp2", 0),
                           ("authored-mode1.cdp2", 1), ("authored-mode2.cdp2", 2)):
        (root / filename).write_bytes(archive(root / "archive-owners", mode))
    (root / "wrong-key.cdp").write_bytes(archive(root / "archive-owners", None, wrong=True))

    invalid = {
        "rights": ('license "Paid content"\ntexture "raw.png"\n', "restricted"),
        "flag": ('drm 1\ntexture "raw.png"\n', "rights-restricted"),
        "variants": ('texture-variants { 0 { diffuse-texture "raw.png" normal-texture "raw.png" } }\n', "diffuse variant"),
        "outside": ('texture "../raw.png"\n', "member name"),
        "missing": ('texture "absent.texture"\n', "Missing authored"),
        "baked": ('texture "unknown.texture"\n', "Baked Classic"),
        "mask-size": ('texture "local.texture"\n', "alpha dimensions"),
        "oversized": ('texture "raw.png"\n', "decoded texture limits"),
        "missing-dependency": ('texture "raw.png"\nkuid-table { owned <kuid2:8123456:194998:2> }\n', None),
    }
    cases = []
    for ordinal, (case, (fields, reason)) in enumerate(invalid.items(), 194150):
        folder = asset(f"invalid/{case}", ordinal, text_config(ordinal, fields).encode())
        pixels(folder / "raw.png", (4097, 1) if case == "oversized" else (16, 15))
        if case == "baked":
            (folder / "unknown.texture").write_bytes(b"FT2E" + bytes(48))
        if case == "mask-size":
            (folder / "local.texture.txt").write_bytes(b"Primary=raw.png\nAlpha=wrong.png\n")
            pixels(folder / "wrong.png", (15, 16))
        cases.append({"name": case, "folder": folder.relative_to(root).as_posix(), "reason": reason})
    write(root / "refusals.json", cases)

    oracle(root, stock_assets, "loose", root / "loose")
    for source in sorted(root.glob("authored*.cdp*")):
        oracle(root, stock_assets, source.name, source)


def digest(data):
    return hashlib.sha256(data).hexdigest()


def write(path, value):
    path.write_text(json.dumps(value, indent=2) + "\n", encoding="utf-8")


def oracle(root, stock_assets, label, source):
    target = root / "oracle" / label
    target.parent.mkdir(exist_ok=True)
    results = package_sources([source], stock_assets, target, directory=True)
    assert all(row["status"] == "prepared" for row in results), results
    paths = json.loads((target / "package.json").read_bytes())
    textures = {}
    for asset in paths["assets"]:
        details = json.loads((target / asset["converted"] / "asset.json").read_bytes())
        with Image.open(target / details["materials"][0]["texture"].removeprefix("addons/")) as image:
            textures[asset["converted"]] = {"dimensions": list(image.size), "rgbaSha256": digest(image.convert("RGBA").tobytes())}
    write(root / "oracle" / (label + ".json"), textures)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("fixture", type=Path)
    parser.add_argument("stock_assets", type=Path)
    inputs = parser.parse_args()
    create(inputs.fixture.resolve(), inputs.stock_assets.resolve())
