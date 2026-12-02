"""Author ordinary Windows BMP ground textures and record the existing host importer output."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
from struct import pack, pack_into

from PIL import Image

from import_local_kuid98 import add_sources, package_sources, source_folder


USER = 8123456
REVISION = 2
WIDTH, HEIGHT = 7, 5


def bitmap(bits, rows, *, topdown=False, palette=(), default_palette=False, gap=b""):
    stride = (WIDTH * (bits // 8) + 3) & ~3
    pixels = bytearray()
    for source_row in rows if topdown else reversed(rows):
        row = bytearray()
        for pixel in source_row:
            if bits == 8:
                row.append(pixel)
            else:
                red, green, blue, unused = pixel
                row.extend((blue, green, red))
                if bits == 32:
                    row.append(unused)
        pixels.extend(row + bytes([173]) * (stride - len(row)))
    table = b"".join(bytes((blue, green, red, reserved)) for red, green, blue, reserved in palette)
    offset = 54 + len(table) + len(gap)
    return (pack("<2sIHHI", b"BM", offset + len(pixels), 0, 0, offset) +
            pack("<IiiHHIIiiII", 40, WIDTH, -HEIGHT if topdown else HEIGHT, 1, bits, 0, 0,
                 0, 0, 0 if default_palette else len(palette), 0) + table + gap + pixels)


def change(blob, offset, fmt, value):
    result = bytearray(blob)
    pack_into(fmt, result, offset, value)
    return bytes(result)


def rgb_rows(seed):
    return [[((13*x + 7*y + seed) % 256, (37*x + 11*y + 21) % 256,
              (29*x + 43*y + 112) % 256, (47*x + 17*y) % 256) for x in range(WIDTH)] for y in range(HEIGHT)]


def expected_rgba(rgb, mask=None):
    flat = [pixel for row in rgb for pixel in row]
    if mask is None:
        return bytes(channel for red, green, blue, _ in flat for channel in (red, green, blue, 255))
    return bytes(channel for (red, green, blue, _), (ar, ag, ab, _) in zip(flat, (p for row in mask for p in row))
                 for channel in (red, green, blue, (19595*ar + 38470*ag + 7471*ab + 32768) >> 16))


def digest(data):
    return sha256(data).hexdigest()


def write_json(path, content):
    path.write_text(json.dumps(content, indent=2) + "\n", encoding="utf-8")


def make_fixture(root, stock, prior=None):
    root.mkdir()
    colors, mask_colors = rgb_rows(27), rgb_rows(98)
    short_palette = [(231, 11, 7, 0), (19, 239, 57, 255), (193, 57, 231, 193),
                     (39, 111, 7, 89), (85, 63, 217, 29)]
    full_palette = [(value, (135 + 3*value) % 256, 255 - value, (5*value) % 256) for value in range(256)]
    short_indices = [[(3*x + 4*y) % len(short_palette) for x in range(WIDTH)] for y in range(HEIGHT)]
    full_indices = [[(53*x + 192*y + 161) % 256 for x in range(WIDTH)] for y in range(HEIGHT)]
    short_rgb = [[short_palette[index] for index in row] for row in short_indices]
    full_rgb = [[full_palette[index] for index in row] for row in full_indices]
    direct32 = bitmap(32, colors)
    top32 = bitmap(32, colors, topdown=True)
    mask32 = bitmap(32, mask_colors, topdown=True)
    short8 = bitmap(8, short_indices, topdown=True, palette=short_palette, gap=b"palette-pixel gap")
    full8 = bitmap(8, full_indices, palette=full_palette, default_palette=True)
    control24 = bitmap(24, colors)

    def owner(group, key, members, binding):
        directory = root / group / source_folder((USER, key, REVISION))
        directory.mkdir(parents=True)
        (directory / "config.txt").write_text(
            f'kuid <kuid2:{USER}:{key}:{REVISION}>\nkind "groundtexture"\n'
            f'username "Authored BMP {key}"\ntexture "{binding}"\n', encoding="utf-8")
        for filename, data in members.items():
            (directory / filename).write_bytes(data)
        return directory.relative_to(root).as_posix()

    positive = []
    for ordinal, (name, source, semantic, mask) in enumerate([
        ("rgb32-bottom-direct", direct32, colors, None),
        ("rgb32-top-direct", top32, colors, None),
        ("indexed-short-top-direct", short8, short_rgb, None),
        ("indexed-default-bottom-direct", full8, full_rgb, None),
        ("indexed-mask", control24, colors, short8),
        ("rgb32-mask", top32, colors, mask32),
        ("rgb24-control", control24, colors, None),
    ], 195510):
        members = {"source.bmp": source}
        binding = "source.bmp"
        if mask is not None:
            members["mask.bmp"] = mask
            members["layer.texture.txt"] = b"Primary=source.bmp\nAlpha=mask.bmp\nTile=st\n"
            binding = "layer.texture"
        origin = owner("source", ordinal, members, binding)
        rgba = expected_rgba(semantic, short_rgb if mask is short8 else mask_colors if mask is mask32 else None)
        positive.append(dict(name=name, source=origin, key=ordinal, rgbaSha256=digest(rgba)))

    direction = lambda value: change(direct32, 22, "<i", value)
    offset = 54 + len(short_palette) * 4 + len(b"palette-pixel gap")
    negative = []
    for ordinal, (name, data, diagnostic) in enumerate([
        ("truncated-raster", direct32[:-1], "pixel extent"),
        ("overlapping-palette", change(short8, 10, "<I", 55), "palette extent"),
        ("oversized-palette-count", change(short8, 46, "<I", 257), "palette extent"),
        ("out-of-range-index", change(short8, offset, "<B", 254), "palette index"),
        ("pixel-offset-past-file", change(direct32, 10, "<I", 0xffffffff), "pixel extent"),
        ("negative-width", change(direct32, 18, "<i", -1), "decoded texture limits"),
        ("zero-height", direction(0), "decoded texture limits"),
        ("largest-negative-height", direction(-0x80000000), "decoded texture limits"),
        ("too-tall-top-down", direction(-4097), "decoded texture limits"),
        ("invalid-planes", change(direct32, 26, "<H", 2), "BMP encoding"),
        ("unsupported-rle8", change(short8, 30, "<I", 1), "BMP encoding"),
        ("unsupported-bitfields", change(direct32, 30, "<I", 3), "BMP encoding"),
    ], 195550):
        origin = owner("invalid", ordinal, {"source.bmp": data}, "source.bmp")
        negative.append(dict(name=name, source=origin, expected=diagnostic))

    packaged = root / "python-package"
    python_direct = root / "python-direct"
    results = package_sources([root / "source"], stock, packaged, directory=True)
    direct_rows = add_sources([root / "source"], python_direct, stock, include_legacy=False)
    assert len(results) == len(direct_rows) == len(positive)
    assert all(row["status"] == "prepared" for row in results), results
    assert all(row["status"] == "installed" for row in direct_rows), direct_rows
    rows = json.loads((packaged / "package.json").read_bytes())["assets"]
    for receipt in positive:
        row = next(row for row in rows if row["content"] == receipt["key"])
        converted = row["converted"] + "/asset.json"
        details = json.loads((packaged / converted).read_bytes())
        texture = details["materials"][0]["texture"].removeprefix("addons/")
        with Image.open(packaged / texture) as image:
            assert image.size == (WIDTH, HEIGHT)
            assert digest(image.convert("RGBA").tobytes()) == receipt["rgbaSha256"], receipt
        direct = python_direct / "UserData" / "local"
        assert (direct / texture).read_bytes() == (packaged / texture).read_bytes()
        assert (direct / converted).read_bytes() == (packaged / converted).read_bytes()
        receipt.update(original=row["folder"], converted=converted, pythonTexture=texture)

    write_json(root / "fixture.json", dict(positive=positive, negative=negative, size=[WIDTH, HEIGHT],
                                           pythonDirectMatchesPortable=True))
    if prior is not None:
        old_package = prior / "python-package"
        def members(folder):
            return {path.relative_to(folder).as_posix(): digest(path.read_bytes())
                    for path in folder.rglob("*") if path.is_file()}
        assert members(old_package) == members(packaged), "Previously valid portable bytes changed"

        invalid_sources = {str((root / row["source"]).resolve()): row["expected"] for row in negative
                           if row["name"] not in ("unsupported-rle8", "unsupported-bitfields")}
        bad_index = change(short8, offset, "<B", 254)
        for key, bad_primary in ((195580, True), (195581, False)):
            members_and_mask = {
                "source.bmp": bad_index if bad_primary else control24,
                "mask.bmp": control24 if bad_primary else bad_index,
                "layer.texture.txt": b"Primary=source.bmp\nAlpha=mask.bmp\n",
            }
            relative = owner("invalid", key, members_and_mask, "layer.texture")
            invalid_sources[str((root / relative).resolve())] = "palette index"

        invalid_paths = list(map(Path, invalid_sources))
        invalid_package = root / "python-invalid-package"
        refusals = {}
        for label, rejected in (
            ("direct", add_sources(invalid_paths, root / "python-invalid-direct", stock, include_legacy=False)),
            ("portable", package_sources(invalid_paths, stock, invalid_package, directory=True)),
        ):
            assert len(rejected) == len(invalid_sources), rejected
            for row in rejected:
                expected = invalid_sources[str(Path(row["source"]).resolve())]
                assert row["status"] == "conversion-failed" and expected in row["reason"], row
            refusals[label] = len(rejected)
        assert not invalid_package.exists()

        runs = bytes(channel for index in reversed(range(HEIGHT)) for channel in (WIDTH, index, 0, 0)) + b"\0\1"
        rle_offset = 54 + 4 * len(short_palette)
        rle = bytearray(bitmap(8, short_indices, palette=short_palette)[:rle_offset] + runs)
        pack_into("<I", rle, 2, len(rle))
        pack_into("<II", rle, 30, 1, len(runs))
        bitfields = bytearray(direct32[:54] + pack("<III", 0xff0000, 0x00ff00, 0x0000ff) + direct32[54:])
        pack_into("<I", bitfields, 2, len(bitfields))
        pack_into("<I", bitfields, 10, 66)
        pack_into("<I", bitfields, 30, 3)
        owner("other-bmp-encodings", 195582, {"source.bmp": bytes(rle)}, "source.bmp")
        owner("other-bmp-encodings", 195583, {"source.bmp": bytes(bitfields)}, "source.bmp")
        out_of_scope = root / "python-other-bmp-package"
        other_results = package_sources([root / "other-bmp-encodings"], stock, out_of_scope, directory=True)
        assert len(other_results) == 2 and all(row["status"] == "prepared" for row in other_results), other_results
        outside_rows = json.loads((out_of_scope / "package.json").read_bytes())["assets"]
        expected_rgb = {195582: [[palette] * WIDTH for palette in short_palette], 195583: colors}
        for row in outside_rows:
            details = json.loads((out_of_scope / row["converted"] / "asset.json").read_bytes())
            texture = details["materials"][0]["texture"].removeprefix("addons/")
            with Image.open(out_of_scope / texture) as image:
                assert image.convert("RGBA").tobytes() == expected_rgba(expected_rgb[row["content"]])
        write_json(root / "python-validated.json", dict(priorValidMembers=len(members(old_package)),
            byteIdenticalValidPackage=True, rejected=refusals, independentOtherBmp=["BI_RLE8", "BI_BITFIELDS"]))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    parser.add_argument("stock", type=Path)
    parser.add_argument('--prior', type=Path)
    args = parser.parse_args()
    make_fixture(args.output.resolve(), args.stock.resolve(), args.prior.resolve() if args.prior else None)
