"""Author independent GE101 lighting panels in loose Classic owners and a CDP2."""

import argparse
from dataclasses import dataclass
import json
from pathlib import Path
import shutil
import struct

from PIL import Image

from check_classic_source_ground_textures98 import archive, native_text
from import_local_kuid98 import package_sources, source_folder
from make_classic_scenery_inbox_fixture98 import chunk, key, oracle, ordinary_config, sha, zstring


DEFAULT, TERMS = 196431, 196432
NAMES = {DEFAULT: "Lighting Fixture Default Panel", TERMS: "Lighting Fixture Authored Panels"}
OFF = (0., 0., 0.)
PAINT = (.3125, .375, .4375)


@dataclass(frozen=True)
class Panel:
    label: str
    ambient: tuple = OFF
    diffuse: tuple = OFF
    specular: tuple = OFF
    emissive: tuple = OFF
    shininess: float = 0.
    textured: bool = False

    @property
    def material(self):
        return self.label + ("*m.onetex" if self.textured else "*m.notex")


PANELS = {
    DEFAULT: [Panel("default lighting", PAINT, PAINT, textured=True)],
    TERMS: [
        Panel("ambient only", ambient=(.6875, .1875, .375)),
        Panel("emission only", emissive=(.0625, .5625, .25)),
        Panel("specular broad", specular=(.75, .5, .3125), shininess=.125),
        Panel("specular narrow", specular=(.75, .5, .3125), shininess=32.),
        Panel("authored textured", ambient=(.125, .3125, .25), diffuse=PAINT,
              specular=(.3125, .125, .0625), emissive=(.1875, .0625, .125), shininess=.375,
              textured=True),
    ],
}


def make_part(part, panel):
    binding = struct.pack("<I", 1) + zstring("panel.texture") + struct.pack("<f", 1.) if panel.textured else b""
    material = (
        struct.pack("<I", 102) + zstring(panel.material) +
        struct.pack("<IIf13fI", 0, 0, 1., *panel.ambient, *panel.diffuse, *panel.specular,
                    *panel.emissive, panel.shininess, int(panel.textured)) + binding
    )
    center_x = part * 2.5
    vertices = [(center_x - .875, 0., .25, 0., 1.),
                (center_x + .875, 0., .25, 1., 1.),
                (center_x - .875, 0., 2.25, 0., 0.),
                (center_x + .875, 0., 2.25, 1., 0.)]
    geometry = (
        struct.pack("<IIfIIII", 101, 0, 0., 4, 2, 6, 0) +
        b"".join(struct.pack("<5f", *row) for row in vertices) +
        struct.pack("<6H", 0, 1, 2, 2, 1, 3) +
        struct.pack("<3f", 0., -1., 0.) * 4
    )
    return chunk(b"CHNK", struct.pack("<II", 1, part) + chunk(b"MATL", material) + chunk(b"GEOM", geometry))


def write_owner(root, content, binary):
    owner = root / source_folder(key(content))
    owner.mkdir(parents=True)
    if binary:
        (owner / "config.chump").write_bytes(ordinary_config(content, NAMES[content], native_text("asset-filename", "panel")))
    else:
        user, asset, revision = key(content)
        (owner / "config.txt").write_text(
            f'kuid <kuid2:{user}:{asset}:{revision}>\nkind "scenery"\n'
            f'username "{NAMES[content]}"\nmesh-table\n{{\n default\n {{\n'
            '  mesh "panel.im"\n  auto-create 1\n }\n}\n',
            encoding="utf-8",
        )
    panels = PANELS[content]
    (owner / "panel.im").write_bytes(chunk(b"JIRF", b"IDXM" + b"".join(
        make_part(i, panel) for i, panel in enumerate(panels))))
    if any(panel.textured for panel in panels):
        (owner / "panel.texture.txt").write_bytes(b'Primary="panel.png"\n')
        Image.new("RGB", (8, 8), (103, 151, 211)).save(owner / "panel.png")


def snapshot(root):
    return {path.relative_to(root).as_posix(): sha(path.read_bytes())
            for path in sorted(root.rglob("*")) if path.is_file()}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("out", type=Path)
    parser.add_argument("assets", type=Path)
    args = parser.parse_args()
    root = args.out.resolve()
    root.mkdir()
    default = root / "default-loose"
    terms = root / "lighting-loose"
    archived = root / "scenery-cdp2-owners"
    write_owner(default, DEFAULT, binary=False)
    write_owner(terms, TERMS, binary=True)
    write_owner(archived, DEFAULT, binary=True)
    shutil.copytree(terms, archived, dirs_exist_ok=True)
    cdp = root / "scenery.cdp2"
    cdp.write_bytes(archive(archived, 2))
    package_sources([default, terms], args.assets, root / "prepared-folder", directory=True)
    assets = []
    for content, panels in PANELS.items():
        author = oracle(root, content)
        for index, (mesh, panel) in enumerate(zip(author["meshes"], panels, strict=True)):
            assert mesh["material"] == panel.material
            assert mesh["color"] == [*panel.diffuse, 1.]
            mesh.update(ambient=panel.ambient, specular=panel.specular, emissive=panel.emissive,
                        shininess=panel.shininess, center=[index * 2.5, 1.25, 0.],
                        defaultLighting=content == DEFAULT)
        assets.append(author)
    document = dict(schema="trainzlab-authored-classic-lighting/1", assets=assets,
                    rawMembers={path.name: snapshot(path) for path in [default, terms, archived]},
                    archives={cdp.name: sha(cdp.read_bytes())})
    (root / "fixture.json").write_text(json.dumps(document, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
