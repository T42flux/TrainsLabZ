"""Generate original, deterministic local add-ons for the Build 98 Save/F2 test."""

import argparse
from pathlib import Path
import struct
import zlib

from import_local_kuid98 import source_folder


USER = 8123456


def png(path, width, height, colors):
    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data))
    rows = b"".join(b"\0" + bytes(
        value for x in range(width) for value in colors[((x // 16) + (y // 16)) % len(colors)])
        for y in range(height))
    path.write_bytes(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 2, 0, 0, 0))
                     + chunk(b"IDAT", zlib.compress(rows)) + chunk(b"IEND", b""))


def im(path, texture, bounds, *, material_type="onetex", environment=None, specular=(0, 0, 0), shininess=0):
    def chunk(tag, data):
        return tag + struct.pack("<I", len(data)) + data
    def string(value):
        raw = value.encode() + b"\0"
        return struct.pack("<I", len(raw)) + raw
    mat = (struct.pack("<I", 102) + string(f"local-fixture*m.{material_type}")
           + struct.pack("<IIf13fII", 0, 1, 1,
                          1, 1, 1, 1, 1, 1, *specular, 0, 0, 0, shininess,
                          int(texture is not None) + int(environment is not None), int(environment is not None)))
    if texture is not None:
        mat += string(texture) + struct.pack("<f", 1)
    if environment is not None:
        reference, strength = environment
        mat += struct.pack("<I", 9) + string(reference) + struct.pack("<f", strength)
    x, y, z = bounds
    faces = [
        ((0, 0, 1), [(-x, -y, z), (x, -y, z), (-x, y, z), (x, y, z)]),
        ((-1, 0, 0), [(-x, -y, 0), (-x, -y, z), (-x, y, 0), (-x, y, z)]),
        ((1, 0, 0), [(x, y, 0), (x, y, z), (x, -y, 0), (x, -y, z)]),
        ((0, -1, 0), [(x, -y, 0), (x, -y, z), (-x, -y, 0), (-x, -y, z)]),
        ((0, 1, 0), [(-x, y, 0), (-x, y, z), (x, y, 0), (x, y, z)]),
    ]
    geom = bytearray(struct.pack("<IIfIIII", 101, 0, 0, 20, 10, 30, 0))
    for _, points in faces:
        for point, uv in zip(points, ((0, 0), (1, 0), (0, 1), (1, 1))):
            geom.extend(struct.pack("<5f", *point, *uv))
    for i in range(0, 20, 4):
        geom.extend(struct.pack("<6H", i, i + 1, i + 2, i + 2, i + 1, i + 3))
    for normal, _ in faces:
        geom.extend(struct.pack("<3f", *normal) * 4)
    body = b"IDXM" + chunk(b"CHNK", struct.pack("<II", 1, 0) + chunk(b"MATL", mat) + chunk(b"GEOM", geom))
    path.write_bytes(chunk(b"JIRF", body))


def create(root):
    for content, kind, name, fields in (
        (193001, "groundtexture", "Local Fixture Teal Ground", 'texture "local.texture"\n'),
        (193002, "scenery", "Local Fixture Violet Marker", 'mesh-table\n{\ndefault\n{\nmesh "local.im"\nauto-create 1\n}\n}\n'),
        (193003, "track", "Local Fixture Ochre Spline", 'asset-filename "local"\ntype "Road"\nisroad 1\nlength 8\nupright 0\n'),
    ):
        target = root / source_folder((USER, content, 2))
        target.mkdir(parents=True, exist_ok=True)
        cfg = f'// Original geometry and texture test fixture\nkuid <kuid2:{USER}:{content}:2>\nkind "{kind}"\nusername "{name}"\n{fields}'
        (target / "config.txt").write_bytes(cfg.encode())
        (target / "local.texture.txt").write_bytes(b"Primary=local.png\n")
        colors = {
            193001: ((19, 132, 118), (28, 192, 168)),
            193002: ((116, 22, 173), (182, 92, 226)),
            193003: ((198, 133, 22), (227, 184, 86)),
        }[content]
        png(target / "local.png", 128, 128, colors)
        if kind != "groundtexture":
            im(target / "local.im", "local.texture", (1.75, 4, 0.08) if kind == "track" else (1.25, 1.25, 3))


def create_finishes(root):
    for content, kind, material in ((193151, "scenery", "gloss"), (193152, "track", "reflect"),
                                    (193153, "scenery", "onetex")):
        target = root / source_folder((USER, content, 2))
        target.mkdir(parents=True)
        fields = 'asset-filename "local"\n'
        if kind == "track":
            fields += 'type "Road"\nisroad 1\nlength 8\nupright 0\n'
        cfg = f'kuid <kuid2:{USER}:{content}:2>\nkind "{kind}"\nusername "Authored fixture {material}"\n{fields}'
        (target / "config.txt").write_bytes(cfg.encode())
        diffuse = b"Primary=local.png\n"
        environment = None
        if material != "onetex":
            diffuse += b"Alpha=mask.png\n"
            png(target / "mask.png", 32, 32, ((32, 32, 32), (224, 224, 224)))
            (target / "environment.texture.txt").write_bytes(b"Primary=environment.png\n")
            png(target / "environment.png", 32, 32, ((15, 207, 196), (227, 36, 19)))
            environment = ("environment.texture", 0.25 if material == "reflect" else 0.75)
        (target / "local.texture.txt").write_bytes(diffuse)
        png(target / "local.png", 32, 32, ((77, 35, 200), (215, 206, 73)))
        options = dict(environment=environment, specular=(0.75, 0.5, 0.25), shininess=0.125) if environment else {}
        im(target / "local.im", "local.texture", (1.75, 4, 0.08) if kind == "track" else (1.25, 1.25, 3),
           material_type=material, **options)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("destination", type=Path)
    parser.add_argument("--finishes", action="store_true", help="Create Gloss, Reflective and ordinary textured controls")
    args = parser.parse_args()
    (create_finishes if args.finishes else create)(args.destination)
