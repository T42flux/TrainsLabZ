"""Author direct Classic rail, road, and single-leaf decorative spline fixtures."""

import argparse
import json
from pathlib import Path
import shutil
import struct

from PIL import Image

from check_classic_source_ground_textures98 import archive, envelope, field, native_key, native_text
from import_local_kuid98 import package_sources, source_folder
from make_classic_scenery_inbox_fixture98 import chunk, key, part, sha, swatch


HERE = Path(__file__).resolve().parent
RAIL, ROAD, DECORATION, REFUSED, VIOLET = 196441, 196442, 196443, 196449, 193002
NAMES = {RAIL: "Fixture Vermilion Tram Rail", ROAD: "Fixture Blue Stripe Road",
         DECORATION: "Fixture Green Screening Fence", REFUSED: "Fixture Unsupported Scripted Spline"}
RAIL_PERIOD, ROAD_PERIOD, FENCE_PERIOD = 8., 6., 5.


def integer(name, value):
    return field(name, 1, struct.pack("<i", value))


def number(name, value):
    return field(name, 2, struct.pack("<f", value))


def binary_config(content, attributes):
    return envelope(native_key("kuid", content) + native_text("kind", "track") +
                    native_text("username", NAMES[content]) + attributes)


def text_config(content, attributes):
    user, asset, revision = key(content)
    return (f'kuid <kuid2:{user}:{asset}:{revision}>\nkind "track"\n'
            f'username "{NAMES[content]}"\n{attributes}')


def owner(root, content):
    path = root / source_folder(key(content))
    path.mkdir(parents=True)
    return path


def mesh(path, panels, texture):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(chunk(b"JIRF", b"IDXM" + b"".join(
        part(index, name, texture + ".texture", tint, vertices, [0, 1, 2, 2, 1, 3], normal, 1)
        for index, (name, tint, vertices, normal) in enumerate(panels))))


def deck(name, tint, width_min, width_max, period, low, high):
    # Native X is lateral, Y longitudinal, Z elevation. Each distinctly
    # authored section spans its full longitudinal mesh period.
    return (name, tint, [(width_min, -period / 2, low, 0., 0.), (width_max, -period / 2, low, 1., 0.),
                         (width_min, period / 2, high, 0., 1.), (width_max, period / 2, high, 1., 1.)],
            (0., 0., 1.))


def textures(path, stem, colors, size=(16, 24)):
    (path / (stem + ".texture.txt")).write_bytes(f'Primary="{stem}.png"\n'.encode())
    swatch(path / (stem + ".png"), size, colors)


def rail(root):
    path = owner(root, RAIL)
    attributes = 'istrack 1\nlength 8\nasset-filename "rail"\nupright 1\nis_silent 1\n'
    (path / "config.txt").write_text(text_config(RAIL, attributes), encoding="utf-8")
    mesh(path / "rail/rail.im",
         [deck("tram rail left", (1., .875, .75), -.8125, -.625, RAIL_PERIOD, .1875, .1875),
          deck("tram rail right", (1., .75, .625), .625, .8125, RAIL_PERIOD, .3125, .3125),
          deck("tram textured slab", (.625, .4375, .375), -1.25, 1.25, RAIL_PERIOD, .0625, .0625)], "tram")
    textures(path / "rail", "tram", [(244, 99, 30), (255, 160, 49)])


def road(root):
    path = owner(root, ROAD)
    # All four legacy roles have different heights, and the secondary road
    # markings share the 6m body's same period and texture.
    attributes = native_text("type", "Road") + integer("istrack", 0) + integer("isroad", 1) + number("length", ROAD_PERIOD)
    attributes += number("grounded", .375) + integer("upright", 0) + integer("is_silent", 0)
    for name, ref in (("asset-filename", "parts/road"), ("initiator", "entry"),
                      ("divider", "divider"), ("terminator", "exit")):
        attributes += native_text(name, ref)
    (path / "config.chump").write_bytes(binary_config(ROAD, attributes))
    mesh(path / "parts/road.im",
         [deck("road blue deck", (.625, .875, 1), -1.6, 1.6, ROAD_PERIOD, .0625, .0625),
          deck("road bright stripe", (.875, 1., 1.), -.1275, .1275, ROAD_PERIOD, .125, .125)], "road")
    mesh(path / "entry.im", [deck("road entry", (.5, .875, 1.), -1.6, 1.6, 2., .1875, .1875)], "road")
    mesh(path / "divider.im", [deck("road central joint", (.75, .875, 1.), -1.65, 1.65, 1.25, .25, .25)], "road")
    mesh(path / "exit.im", [deck("road exit", (1., .875, 1.), -1.6, 1.6, 2.5, .3125, .3125)], "road")
    textures(path, "road", [(12, 119, 241), (11, 210, 245)], (24, 16))


def fence(root):
    path = owner(root, DECORATION)
    tree = field("track-lod-tree", 0, native_text("mesh", "screening"))
    track = field("track", 0, number("mesh-length", FENCE_PERIOD) + tree)
    slot = field("screening", 0, native_text("mesh", "parts/body.im") + integer("auto-create", 1))
    (path / "config.chump").write_bytes(binary_config(DECORATION,
        integer("istrack", 0) + integer("upright", 1) + field("mesh-table", 0, slot) + track))
    vertices = [(0., -2.5, .25, 0., 0.), (0., 2.5, .25, 1., 0.),
                (0., -2.5, 1.875, 0., 1.), (0., 2.5, 1.875, 1., 1.)]
    mesh(path / "parts/body.im", [("screen green body", (.75, 1., .75), vertices, (1., 0., 0.))], "screen")
    textures(path / "parts", "screen", [(8, 175, 57), (79, 242, 57)])


def for_archive(source, collection, content, config=None):
    child = collection / source_folder(key(content))
    shutil.copytree(source / source_folder(key(content)), child,
                    ignore=shutil.ignore_patterns("config.txt") if config else None)
    if config:
        (child / "config.chump").write_bytes(config)
    return child


def filenames(root):
    return {path.relative_to(root).as_posix(): sha(path.read_bytes())
            for path in sorted(root.rglob("*")) if path.is_file()}


def spline_oracle(root, content):
    prepared = root / "prepared-folder"
    resource = prepared / "converted" / "-".join(map(str, key(content)))
    document = json.loads((resource / "asset.json").read_bytes())
    raw = (resource / "meshes.bin").read_bytes()
    magic, version, total = struct.unpack_from("<4sII", raw)
    assert (magic, version) == (b"TLCM", 1)
    offset, meshes = 12, []
    for ordinal in range(total):
        vertices, indices, material = struct.unpack_from("<III", raw, offset)
        begin = offset + 12
        end = begin + 32 * vertices + 4 * indices
        assert struct.unpack_from("<I", raw, end)[0] == ordinal
        offset = end + 4
        mat = document["materials"][material]
        texture = prepared / "textures" / mat["texture"].rsplit("/", 1)[-1]
        with Image.open(texture) as decoded:
            rgba = decoded.convert("RGBA")
            elevations = [struct.unpack_from("<f", raw, begin + point * 32 + 4)[0] for point in range(vertices)]
            meshes.append(dict(ordinal=ordinal, vertices=vertices, indices=indices, geometrySha256=sha(raw[begin:end]),
                               material=mat["name"], color=mat["baseColor"], width=rgba.width, height=rgba.height,
                               rgbaSha256=sha(rgba.tobytes()), heightRange=[min(elevations), max(elevations)]))
    assert struct.unpack_from("<I", raw, offset)[0] == total
    offset += 4
    for mesh in meshes:
        name_length, = struct.unpack_from("<I", raw, offset)
        offset += 4
        mesh["name"] = raw[offset:offset + name_length].decode()
        offset += name_length
    assert offset == len(raw)
    return dict(kuid=":".join(map(str, key(content))), name=document["name"], meshes=meshes,
                hostMeshSha256=sha(raw), spline=document["spline"])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("out", type=Path)
    parser.add_argument("assets", type=Path)
    args = parser.parse_args()
    root = args.out.resolve()
    root.mkdir()
    rail_root, road_root, fence_root = (root / name for name in ["rail-loose", "road-loose", "fence-loose"])
    rail(rail_root)
    road(road_root)
    fence(fence_root)
    sources = (rail_root, road_root, fence_root)
    collection = root / "spline-cdp2-owners"
    rail_attributes = integer("istrack", 1) + number("length", RAIL_PERIOD) + native_text("asset-filename", "rail")
    rail_attributes += integer("upright", 1) + integer("is_silent", 1)
    for_archive(rail_root, collection, RAIL, binary_config(RAIL, rail_attributes))
    for_archive(road_root, collection, ROAD)
    for_archive(fence_root, collection, DECORATION)
    (root / "splines.cdp2").write_bytes(archive(collection, 2))

    mixed = root / "mixed-owners"
    shutil.copytree(collection, mixed)
    for_archive(HERE / "raw-static-scenery-fixture98-r2/scenery-cdp2-owners", mixed, VIOLET)
    (root / "mixed.cdp2").write_bytes(archive(mixed, 2))
    refused = root / "mixed-unsupported"
    shutil.copytree(mixed, refused)
    unsupported = refused / source_folder(key(REFUSED))
    shutil.copytree(collection / source_folder(key(RAIL)), unsupported)
    (unsupported / "config.chump").write_bytes(binary_config(REFUSED,
        rail_attributes + native_text("script", "ProjectFixtureNoRuntime")))
    (root / "mixed-unsupported.cdp2").write_bytes(archive(refused, 2))
    package_sources(sources, args.assets, root / "prepared-folder", directory=True)
    assets = []
    for content, source in zip((RAIL, ROAD, DECORATION), sources, strict=True):
        asset = spline_oracle(root, content)
        asset.update(source=source.name, sourceFiles=filenames(source))
        assets.append(asset)
    report = dict(schema="trainzlab-authored-classic-splines/1", assets=assets,
                  mixedSceneryKey=":".join(map(str, key(VIOLET))),
                  unsupportedKey=":".join(map(str, key(REFUSED))),
                  archiveHashes={path.name: sha(path.read_bytes()) for path in sorted(root.glob("*.cdp2"))},
                  mixedFiles={path.name: filenames(path) for path in (mixed, refused)})
    (root / "fixture.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
