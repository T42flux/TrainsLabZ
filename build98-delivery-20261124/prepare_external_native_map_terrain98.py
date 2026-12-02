"""Bake Source64 Map tiles from verified imported Classic ground and its bound diffuse bank."""

import argparse
from hashlib import sha256
from pathlib import Path, PurePosixPath
import struct

from PIL import Image

from prepare_classic_route_ground98 import source_boards
from stage_highland_scene_preparation98 import digest, read, write
from native_map_terrain74 import bake


SOURCES = {
    "northbay-county-ts10": ("44700:829045:1", "557dcfd4e957fd5f9bffeb43f5762f5dda9457df9fbce670ba1826d4bfc0029a",
                             "1a2d952c0a83cf15272d8814c70151747a2fd4f23e4199aa851ce70ee924e77d", 13, 30),
    "highland-valley-industries-trs22": ("852338:100184:0", "ccf77a0c2bcb3ee9182ee6501d0b4e2cdc3b099321288d4bd3f1a513e427ed34",
                                        "6f55eac212ead5058452d772fb09b8d5475afa572e5947460ee604a02d081f71", 28, 4),
    "highland-valley-industries-legacy": ("946830:100004:0", "a8d5ab843e0ed5c62f9781334625b93b7be18fcad3cf6c260a78db72ddd7db71",
                                         "7acbe2d2d4e2698c726361b7f36a9321bec729d55b1c6b22f6319871d9ede99b", 14, 18),
}


def exact(path, expected):
    if digest(path) != expected:
        raise ValueError("Original Map terrain source changed: " + str(path))


def float32(value):
    return struct.unpack("<f", struct.pack("<f", value))[0]


def texture_input(catalogue, ground, row):
    image = row["diffuse"]
    texture = PurePosixPath(image["texture"])
    if len(texture.parts) == 2 and texture.parts[0] == "textures":
        candidates = [catalogue / texture]
    elif len(texture.parts) == 3 and texture.parts[:2] == ("addons", "textures"):
        member = PurePosixPath(*texture.parts[1:])
        candidates = [ground / member, catalogue / "surveyor-paint98" / member]
    else:
        raise ValueError("Unexpected source ground image path")
    path = next((item for item in candidates if item.is_file()), None)
    if path is None:
        raise ValueError("The ground bank lacks a bound Map diffuse image: " + row["wireKuid"])
    exact(path, image["sha256"])
    if path.stat().st_size != image["bytes"]:
        raise ValueError("Bound diffuse image extent changed")
    with Image.open(path) as source:
        if source.format != "PNG" or list(source.size) != image["dimensions"]:
            raise ValueError("Unexpected decoded ground texture format")
        rgb = source.convert("RGB")
        pixels = rgb.width * rgb.height
        sums = [sum(value * frequency for value, frequency in enumerate(channel.histogram())) for channel in rgb.split()]
    average = [float32(total / (pixels * 255)) for total in sums]
    return dict(wireKuid=row["wireKuid"], bindingKuid=row["bindingKuid"], texture=image["texture"],
                diffuseSha256=image["sha256"], texels=pixels, rgbChannelSums=sums, average=average,
                method="mean of exact admitted RGB diffuse texels, alpha excluded")


def prepare(resources, slug, output):
    route, gnd_sha, ground_sha, version, count = SOURCES[slug]
    map_root = resources / "maps" / slug
    authority = read(map_root / "manifest.json")
    coverage = read(map_root / "import_coverage.json")["sourceHashes"]
    ground = map_root / "external-ground-catalogue"
    exact(ground / "manifest.json", ground_sha)
    bank = read(ground / "manifest.json")
    if (authority["sourceRoute"]["kuid"] != route or authority["externalGroundCatalogue98"]["manifestSha256"] != ground_sha or
            bank["routeKuid"] != route or bank["sourceGndSha256"] != coverage["mapfile.gnd"] or coverage["mapfile.gnd"] != gnd_sha):
        raise ValueError("The Map bake ground bank belongs to a different route")
    source = map_root / "native-source/route"
    actual_version, boards, source_hashes = source_boards(source)
    if actual_version != version or len(boards) != count or source_hashes != bank["sourceHashes"] or source_hashes["mapfile.gnd"] != gnd_sha:
        raise ValueError("The original Classic ground membership differs")
    catalogue = (resources / read(resources / "manifest.json")["catalog"]).parent
    palette = {tuple(map(int, row["wireKuid"].split(":"))): texture_input(catalogue, ground, row) for row in bank["entries"]}
    if len(palette) != len(bank["entries"]):
        raise ValueError("The source paint bank shadowed a wire identity")
    used = {board.palette[index] for board in boards for tiles in board.paint for index, weight, rotation in tiles}
    if None in used or not used <= set(palette):
        raise ValueError("Original paint layer has no proven Map diffuse source")

    payloads = {}
    board_rows = []
    for board in boards:
        # The reviewed Source64 raster receives the palette through the original
        # board-local table. Use exact wire keys, including the saved revision.
        table = [{"user": slot[0], "content": slot[1], "version": slot[2]} if slot else None for slot in board.palette]
        board_used = {board.palette[index] for tiles in board.paint for index, weight, rotation in tiles}
        averages = {}
        for slot in board_used:
            value = palette[slot]["average"]
            if slot[:2] in averages and averages[slot[:2]] != value:
                raise ValueError("Two different Map binding revisions share one base key on a board")
            averages[slot[:2]] = value
        shape = dict(table=table, water=board.water,
                     verts=[dict(height=height, layers=paint) for height, paint in zip(board.heights, board.paint, strict=True)])
        rgb = bake(shape, averages)
        if len(rgb) != 64 * 64 * 3:
            raise ValueError("The production Source64 raster emitted another extent")
        h, v = board.origin_h, board.origin_v
        path = f"native_map_terrain/board_{h}_{v}.rgb"
        payloads[path] = rgb
        board_rows.append(dict(h=h, v=v, file=path, rgbSha256=sha256(rgb).hexdigest(),
                          sourceHeightSha256=sha256(board.height_words).hexdigest(), sourceWaterSha256=sha256(board.water_words).hexdigest()))
    map_manifest = dict(schema="original-map-terrain/1", mapId=slug, routeKuid=route, sourceGndSha256=gnd_sha,
                        sourceGndVersion=version, sourceHashes=source_hashes, sourceGroundBankSha256=ground_sha, sourceGridVertices=76,
                        width=64, height=64, format="RGB8", boardMetres=720, rowDirection="source-positive-v", textureFilter="linear",
                        textureWrap="repeat", producer="native_map_terrain74.bake",
                        qualification="Original GND words and admitted paint RGB texel means. No original route screenshot or native texture-header parity measurement.",
                        palettes=[palette[key] for key in sorted(used)], boards=board_rows)
    output.mkdir()
    (output / "native_map_terrain").mkdir()
    for name, data in payloads.items():
        (output / name).write_bytes(data)
    write(output / "native_map_terrain.json", map_manifest)
    write(output / "receipt.json", dict(map=slug, routeKuid=route, manifestSha256=digest(output / "native_map_terrain.json"),
          sourceGndSha256=gnd_sha, sourceGroundBankSha256=ground_sha, boardCount=count,
          paletteCount=len(used), revisionAliases=sum(row["wireKuid"] != row["bindingKuid"] for row in map_manifest["palettes"]),
          rgbBytes=sum(map(len, payloads.values())), members={name: sha256(data).hexdigest() for name, data in payloads.items()}))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("resources", type=Path)
    parser.add_argument("slug", choices=SOURCES)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    prepare(args.resources, args.slug, args.output)
