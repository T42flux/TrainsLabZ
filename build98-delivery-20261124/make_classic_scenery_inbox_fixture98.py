"""Author raw static scenery and record the existing Python host conversion."""

import argparse
import hashlib
import json
from pathlib import Path
import shutil
import struct

from PIL import Image

from check_classic_source_ground_textures98 import USER, REVISION, archive, envelope, field, native_key, native_text
from import_local_kuid98 import package_sources, source_folder


HERE = Path(__file__).resolve().parent
VIOLET, COPPER, CYAN, CONSIST = 193002, 196421, 195201, 410081


def key(content):
    return USER, content, REVISION


def sha(data):
    return hashlib.sha256(data).hexdigest()


def ordinary_config(content, name, fields):
    return envelope(native_key("kuid", content) + native_text("kind", "scenery") +
                    native_text("username", name) + fields)


def chunk(tag, payload):
    return tag + struct.pack("<I", len(payload)) + payload


def zstring(value):
    data = value.encode() + b"\0"
    return struct.pack("<I", len(data)) + data


def part(number, name, texture, color, vertices, indices, normal, role):
    material = (struct.pack("<I", 102) + zstring(name + "*m.onetex") +
                struct.pack("<IIf13fII", 0, 1, 1, *color, *color, 0, 0, 0, 0, 0, 0, 0, 1, role) +
                zstring(texture) + struct.pack("<f", 1))
    geometry = (struct.pack("<IIfIIII", 101, 0, 0, len(vertices), len(indices) // 3, len(indices), 0) +
                b"".join(struct.pack("<5f", *row) for row in vertices) +
                struct.pack(f"<{len(indices)}H", *indices) + struct.pack("<3f", *normal) * len(vertices))
    return chunk(b"CHNK", struct.pack("<II", 1, number) + chunk(b"MATL", material) + chunk(b"GEOM", geometry))


def swatch(path, size, colors, mode="RGB"):
    image = Image.new(mode, size)
    image.putdata([colors[(x // 5 + y // 7) % len(colors)]
                   for y in range(size[1]) for x in range(size[0])])
    image.save(path)


def copper(path, role):
    parts = path / "parts"
    textures = parts / "colors"
    textures.mkdir(parents=True)
    stem = native_text("asset-filename", "parts/asym")
    angle = field("rotstep", 1, struct.pack("<i", 15))
    (path / "config.chump").write_bytes(ordinary_config(COPPER, "Test Scenery Copper Crest", stem + angle))
    body = part(0, "test copper crest", "colors/copper.texture", (1, .875, .75),
                [(-3.5, -1.25, 0, 0, 1), (2.25, -1.25, .375, 1, 1),
                 (-.875, -1.25, 4.25, .4, 0), (1.25, 2.375, .125, .5, .9),
                 (.5, 1, 3.625, .75, .13)],
                [0, 1, 2, 0, 2, 4, 0, 4, 3, 1, 3, 4, 1, 4, 2], (0, -1, 0), role)
    crest = part(1, "test teal window", "colors/teal.texture", (.875, 1, 1),
                 [(-1.5, -1.5, 2, 0, 1), (1.75, -1.5, 2.125, 1, 1),
                  (-.625, -1.5, 3.625, .2, 0), (.625, -1.5, 3.375, .85, .2)],
                 [0, 1, 2, 1, 3, 2], (0, -1, 0), role)
    (parts / "asym.im").write_bytes(chunk(b"JIRF", b"IDXM" + body + crest))
    (textures / "copper.texture.txt").write_bytes(b'Primary="copper.png"\n')
    (textures / "teal.texture.txt").write_bytes(b'Primary="teal.png"\nAlpha="mask.png"\n')
    swatch(textures / "copper.png", (32, 24), [(251, 127, 23), (220, 52, 15)])
    swatch(textures / "teal.png", (24, 32), [(13, 209, 176), (9, 118, 169)])
    swatch(textures / "mask.png", (24, 32), [255, 160], "L")


def oracle(root, content):
    prepared = root / "prepared-folder"
    resource = prepared / "converted" / f"{USER}-{content}-{REVISION}"
    document = json.loads((resource / "asset.json").read_bytes())
    raw = (resource / "meshes.bin").read_bytes()
    magic, version, total = struct.unpack_from("<4sII", raw)
    assert (magic, version) == (b"TLCM", 1)
    offset, meshes = 12, []
    for ordinal in range(total):
        vertices, indices, material = struct.unpack_from("<III", raw, offset)
        begin = offset + 12
        middle = begin + 32 * vertices
        end = middle + 4 * indices
        assert struct.unpack_from("<I", raw, end)[0] == ordinal
        offset = end + 4
        mat = document["materials"][material]
        tex = prepared / "textures" / mat["texture"].rsplit("/", 1)[-1]
        with Image.open(tex) as decoded:
            rgba = decoded.convert("RGBA")
            meshes.append(dict(ordinal=ordinal, vertices=vertices, indices=indices, geometrySha256=sha(raw[begin:end]),
                               material=mat["name"], color=mat["baseColor"], width=rgba.width, height=rgba.height,
                               rgbaSha256=sha(rgba.tobytes()), alphaRange=rgba.getchannel("A").getextrema()))
    return dict(kuid=":".join(map(str, key(content))), name=document["name"], rotationRadians=document["rotationRadians"],
                meshes=meshes, hostMeshSha256=sha(raw))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("out", type=Path)
    parser.add_argument("assets", type=Path)
    parser.add_argument("--diffuse-role", choices=(0, 1), type=int, default=0)
    parser.add_argument("--refusals-from", type=Path,
                        help="Write separate failed mixtures from this already-sealed positive fixture")
    args = parser.parse_args()
    root = args.out.resolve()
    root.mkdir()
    if args.refusals_from:
        broken = root / "mixed-no-scenery-model"
        shutil.copytree(args.refusals_from / "mixed-owners", broken, ignore=shutil.ignore_patterns("asym.im"))
        archive_path = root / "mixed-no-scenery-model.cdp2"
        archive_path.write_bytes(archive(broken, 2))
        document = dict(reason="Copper Crest config names parts/asym but the IM is absent",
                        survivingKeys=[":".join(map(str, key(content))) for content in (VIOLET, CYAN, CONSIST)],
                        archiveSha256=sha(archive_path.read_bytes()),
                        rawMembers={path.relative_to(broken).as_posix(): sha(path.read_bytes())
                                    for path in sorted(broken.rglob("*")) if path.is_file()})
        (root / "fixture.json").write_text(json.dumps(document, indent=2) + "\n", encoding="utf-8")
        return
    text = root / "loose-text" / source_folder(key(VIOLET))
    shutil.copytree(HERE / "r705-public-vehicle-source-cli" / "new-source" / source_folder(key(VIOLET)), text)
    if args.diffuse_role:
        violet = text / "local.im"
        raw = bytearray(violet.read_bytes())
        texture = zstring("local.texture")
        assert raw.count(texture) == 1
        location = raw.index(texture) - 4
        assert struct.unpack_from("<I", raw, location)[0] == 0
        struct.pack_into("<I", raw, location, args.diffuse_role)
        violet.write_bytes(raw)
    loose_copper = root / "loose-chump" / source_folder(key(COPPER))
    copper(loose_copper, args.diffuse_role)
    cdp_only = root / "scenery-cdp2-owners"
    violet_bin = cdp_only / source_folder(key(VIOLET))
    shutil.copytree(text, violet_bin, ignore=shutil.ignore_patterns("config.txt"))
    table = field("mesh-table", 0, field("default", 0, native_text("mesh", "local.im") +
                                       field("auto-create", 1, struct.pack("<i", 1))))
    (violet_bin / "config.chump").write_bytes(ordinary_config(VIOLET, "Local Fixture Violet Marker", table))
    shutil.copytree(loose_copper, cdp_only / source_folder(key(COPPER)))
    (root / "scenery.cdp2").write_bytes(archive(cdp_only, 2))
    mixed = root / "mixed-owners"
    shutil.copytree(cdp_only, mixed)
    cyan_dir = HERE / "r713-raw-ground-inbox-fixture-r2" / "hash-owners" / source_folder(key(CYAN))
    shutil.copytree(cyan_dir, mixed / source_folder(key(CYAN)))
    consist = mixed / source_folder(key(CONSIST))
    consist.mkdir(parents=True)
    shutil.copyfile(HERE / "r710-raw-classic-consist-fixture" / "standalone.chump", consist / "config.chump")
    (root / "mixed.cdp2").write_bytes(archive(mixed, 2))
    package_sources([text.parent.parent, loose_copper.parent.parent], args.assets, root / "prepared-folder", directory=True)
    document = dict(diffuseRole=args.diffuse_role, assets=[oracle(root, content) for content in (VIOLET, COPPER)],
                    rawMembers={path.relative_to(root).as_posix(): sha(path.read_bytes())
                                for prefix in ("loose-text", "loose-chump", "scenery-cdp2-owners", "mixed-owners")
                                for path in sorted((root / prefix).rglob("*")) if path.is_file()},
                    archives={path.name: sha(path.read_bytes()) for path in sorted(root.glob("*.cdp2"))})
    (root / "fixture.json").write_text(json.dumps(document, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
