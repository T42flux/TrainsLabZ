"""Author reflective and tangent-bearing wagons and prepare independent Python-host controls."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
import shutil
import struct

from check_classic_vehicle_source_cli98 import write_stored_cdp
from check_prepared_vehicle_bump98 import add_authored_normal
from import_local_kuid98 import label, package_sources, source_folder
from make_classic_passive_vehicle_intake_fixture98 import BOGEY, CAR
from make_local_kuid_fixture98 import png


def section(tag, body):
    return tag + struct.pack("<I", len(body)) + body


def fields(blob):
    offset = 0
    while offset < len(blob):
        tag, length = struct.unpack_from("<4sI", blob, offset)
        end = offset + 8 + length
        if end > len(blob):
            raise ValueError("Unexpected fixture IM section extent.")
        yield tag, blob[offset + 8:end]
        offset = end


def replace_mesh_section(path, tag, replacement):
    before = path.read_bytes()
    assert before[:4] == b"JIRF" and before[8:12] == b"IDXM"
    children = []
    for owner, data in fields(before[12:]):
        if owner == b"CHNK":
            data = data[:8] + b"".join(section(kind, replacement(payload) if kind == tag else payload)
                                      for kind, payload in fields(data[8:]))
        children.append(section(owner, data))
    path.write_bytes(section(b"JIRF", b"IDXM" + b"".join(children)))


def matl_string(value):
    raw = value.encode("ascii") + b"\0"
    return struct.pack("<I", len(raw)) + raw


def reflect(folder, bad_alias=False):
    rows = [(9, "earlier.texture", .25), (1, "local.texture", 1.),
            (3, "earlier.texture" if bad_alias else "local.texture", .625), (9, "selected.texture", .75)]
    terms = [.25, .375, .5, .75, .875, 1., .5, .25, .125, .125, 0., .0625, 7.]
    material = (struct.pack("<I", 102) + matl_string("Authored mixed finish.m.reflect")
                + struct.pack("<IIf13fI", 0, 1, .875, *terms, len(rows)))
    material += b"".join(struct.pack("<I", role) + matl_string(path) + struct.pack("<f", amount)
                         for role, path, amount in rows)
    replace_mesh_section(folder / "local.im", b"MATL", lambda _: material)
    for name, colors in (("earlier", ((50, 180, 65), (40, 200, 50))),
                         ("selected", ((160, 70, 220), (90, 25, 160)))):
        png(folder / (name + ".png"), 32, 32, colors)
        (folder / (name + ".texture.txt")).write_text("Primary=" + name + ".png\n", encoding="ascii")


def tangent_case(data, case):
    version, flags, tangent_flag, area, vertices, faces, indices, normals, influences, parent = struct.unpack_from("<IIIf6I", data)
    assert version == 201 and tangent_flag == 1 and normals == 0
    pos_end = 40 + vertices * 20
    source_faces = list(struct.iter_unpack("<3H", data[pos_end:pos_end + indices * 2]))
    after_faces = data[pos_end + indices * 2:]
    points = source_faces[0]
    defect = next(index for index in range(vertices) if index not in points) if case == "zero-area" else points[0]
    tangent_at = vertices * 12 + defect * 12
    malformed = after_faces[:tangent_at] + struct.pack("<I", 0x7FC00000) + after_faces[tangent_at + 4:]
    if case == "drawable":
        return data[:pos_end + indices * 2] + malformed
    if case == "truncated":
        return data[:-1]
    rows = (*points, defect, points[0], points[0])
    header = struct.pack("<IIIf6I", version, flags, tangent_flag, area, vertices, 2, len(rows), normals, influences, parent)
    return header + data[40:pos_end] + struct.pack("<6H", *rows) + malformed


def generate(base, assets, output):
    result = {}
    output.mkdir()
    positives = ("ordinary", "reflect-only", "bump-only", "reflect-and-bump", "zero-area")
    for name in (*positives, "drawable", "truncated", "missing-tangents", "bad-reflect-alias"):
        case = output / name
        source = case / "owners"
        shutil.copytree(base / "wagon-owners", source)
        body, truck = (source / source_folder(owner) for owner in (CAR, BOGEY))
        if name not in ("ordinary", "bump-only"):
            reflect(body, name == "bad-reflect-alias")
        if name not in ("ordinary", "reflect-only"):
            original_geom = next(payload for outer, outer_payload in fields((truck / "local.im").read_bytes()[12:])
                                 if outer == b"CHNK" for inner, payload in fields(outer_payload[8:]) if inner == b"GEOM")
            add_authored_normal(truck, ((128, 128, 255), (190, 153, 234)))
            if name in ("zero-area", "drawable", "truncated"):
                replace_mesh_section(truck / "local.im", b"GEOM", lambda data: tangent_case(data, name))
            elif name == "missing-tangents":
                replace_mesh_section(truck / "local.im", b"GEOM", lambda _: original_geom)

        archive = case / "owners.cdp2"
        write_stored_cdp(source, archive)
        result[name] = dict(archiveSha256=sha256(archive.read_bytes()).hexdigest())
        if name in positives:
            host = case / "host"
            package_sources([source], assets, host, directory=True)
            vehicle = host / "vehicles" / label(CAR).replace(":", "-")
            result[name]["host"] = vehicle.relative_to(output).as_posix()
            for member in (vehicle / "meshes.bin", vehicle / "bump_tangents.bin"):
                if member.is_file():
                    result[name][member.name] = sha256(member.read_bytes()).hexdigest()
    (output / "fixture.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("base", type=Path)
    parser.add_argument("assets", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    generate(args.base, args.assets, args.output)
