"""Author independent asymmetric rigid spline modules and pack their host oracle."""
import argparse
from hashlib import sha256
import json
from pathlib import Path
import struct

from import_local_kuid98 import package_sources, source_folder
from make_classic_scenery_inbox_fixture98 import chunk, zstring
from make_local_kuid_fixture98 import create as old_fixture, create_finishes, png, USER


FENCE, RAIL, GLOSS, BASELINE, LEGACY_REFLECT = 197501, 197502, 197503, 193003, 193152


def part(index, label, points, *, bindings=(), shininess=0, specular=(0, 0, 0), diffuse=(.625, .75, .875)):
    opacity = 1.
    material = (struct.pack("<I", 102) + zstring(label) +
                struct.pack("<IIf13fI", 0, index % 2, opacity, *diffuse, *diffuse, *specular, 0., 0., 0.,
                            shininess, len(bindings)))
    for role, reference, amount in bindings:
        material += struct.pack("<I", role) + zstring(reference) + struct.pack("<f", amount)
    geom = (struct.pack("<IIfIIII", 101, 0, 0., 3, 1, 3, 0) +
            b"".join(struct.pack("<5f", *row) for row in points) + struct.pack("<3H", 2, 0, 1) +
            struct.pack("<9f", 0., .75, .25, .5, -.5, .5, -.5, .25, .75))
    return chunk(b"CHNK", struct.pack("<II", 1, (index + 1) * 3) + chunk(b"MATL", material) + chunk(b"GEOM", geom))


def geometry(center, extent, shift=0):
    return [(.25 + shift, center - extent, .125, .625, .375),
            (-1.75 + shift, center, 1.125, .125, .875),
            (1.5 + shift, center + extent, .625, .875, .125)]


def im(path, *parts):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(chunk(b"JIRF", b"IDXM" + b"".join(parts)))


def config(root, content, name, fields):
    target = root / source_folder((USER, content, 2))
    target.mkdir(parents=True)
    (target / "config.txt").write_text(f'kuid <kuid2:{USER}:{content}:2>\nkind "track"\nusername "{name}"\n{fields}',
                                       encoding="utf-8", newline="\n")
    return target


def textures(path):
    path.mkdir(parents=True, exist_ok=True)
    (path / "panel.texture.txt").write_bytes(b'Primary="base.png"\nAlpha="mask.png"\n')
    (path / "shine.texture.txt").write_bytes(b'Primary="shine.png"\n')
    png(path / "base.png", 32, 32, ((23, 113, 159), (83, 179, 212)))
    png(path / "mask.png", 32, 32, ((65, 65, 65), (234, 234, 234)))
    png(path / "shine.png", 32, 32, ((247, 153, 71), (20, 176, 214)))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("out", type=Path)
    parser.add_argument("assets", type=Path)
    args = parser.parse_args()
    root, stock = args.out.resolve(), args.assets.resolve()
    root.mkdir()
    raw = root / "authored"
    fence = config(raw, FENCE, "Fixture Woven Boundary", '''type "Fence"
length 11.5
asset-filename "modules/main"
initiator "caps/start"
divider "caps/start"
terminator "caps/end.pm"
upright 1
''')
    textures(fence / "colors")
    im(fence / "modules/main/main.im", part(0, "slat*m.onetex", geometry(-4, 4.5), bindings=[(1, "../../colors/panel.texture", 1)]),
       part(1, "post*m.notex", geometry(2, .25, .125)))
    im(fence / "caps/start.im", part(0, "post*m.notex", geometry(1, 1.125, -.125)))
    im(fence / "caps/end.pm", part(0, "post*m.notex", geometry(8, 0, .5)))

    rail = config(raw, RAIL, "Fixture Offset Rail", '''istrack 1
grounded -0.125
is_silent 1
track
{
 mesh-length 9.25
 track-lod-tree
 {
  mesh body
 }
}
mesh-table
{
 body
 {
  mesh "running/profile.im"
  auto-create 1
 }
}
''')
    textures(rail / "running")
    im(rail / "running/profile.im", part(1, "rail*m.onetex", geometry(3, 4.625), bindings=[(1, "panel.texture", 1)]),
       part(0, "bed*m.notex", geometry(-1, 4.125)))

    gloss = config(raw, GLOSS, "Fixture Glazed Paving", 'isroad 1\nlength 7\nasset-filename "road"\n')
    textures(gloss)
    bindings = [(9, "shine.texture", .3125), (1, "panel.texture", 1)]
    im(gloss / "road.im", part(0, "paving*m.gloss", geometry(-.5, 3.5), bindings=bindings,
                                shininess=.25, specular=(.75, .5, .25)),
       part(0, "paving*m.gloss", geometry(.5, 3.5), bindings=[(9, "shine.texture", .625), bindings[1]],
            shininess=.125, specular=(.75, .5, .25)))

    old = root / "old-fixtures"
    old_fixture(old)
    create_finishes(old)
    baseline = old / source_folder((USER, BASELINE, 2))
    companion = root / "role-one-outrigger" / source_folder((USER, BASELINE, 2))
    companion.mkdir(parents=True)
    for file in baseline.iterdir():
        data = bytearray(file.read_bytes())
        if file.suffix == ".im":
            path = zstring("local.texture")
            assert data.count(path) == 1
            offset = data.index(path) - 4
            assert struct.unpack_from("<I", data, offset) == (0,)
            struct.pack_into("<I", data, offset, 1)
        (companion / file.name).write_bytes(data)

    def owner(content, directory, references, accept=True):
        files = {path.relative_to(directory).as_posix(): sha256(path.read_bytes()).hexdigest()
                 for path in sorted(directory.rglob("*")) if path.is_file()}
        return dict(content=content, root=directory.relative_to(root).as_posix(), references=references,
                    files=files, accept=accept)

    owners = [owner(FENCE, fence, ["modules/main", "caps/start", "caps/start", "caps/end.pm"]),
              owner(RAIL, rail, ["running/profile.im", None, None, None]),
              owner(GLOSS, gloss, ["road", None, None, None]),
              owner(LEGACY_REFLECT, old / source_folder((USER, LEGACY_REFLECT, 2)), ["local", None, None, None]),
              owner(BASELINE, companion, ["local", None, None, None]),
              owner(BASELINE, baseline, ["local", None, None, None], False)]
    result = package_sources([root / case["root"] for case in owners if case["accept"]], stock,
                             root / "host-prepared", directory=True)
    assert len(result) == 5 and all(row["status"] == "prepared" for row in result), result
    result = package_sources([baseline], stock, root / "old-prepared", directory=True)
    assert len(result) == 1 and result[0]["status"] == "prepared", result
    (root / "fixture.json").write_text(json.dumps(owners, indent=2) + "\n", encoding="utf-8")
    print("Prepared five authored positives and retained the older synthetic role-0 prepared control")


if __name__ == "__main__":
    main()
