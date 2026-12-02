"""Project exact rigid Coast Daylight INFL vertices and preserve the source KIN joins."""

import argparse
from collections import defaultdict
import json
import math
from pathlib import Path
import struct
from tempfile import TemporaryDirectory

from import_local_kuid98 import Conversion, flatten_mesh, parse_jirf, scan_cdp, write_json
from build55_crossing_anim import Kin
from prepare_older_highland_daylight_parts98 import SOURCES
from prepare_older_highland_daylight_tender98 import attachment_rows, pin, require
from prepare_powered_vehicle98 import PreparedSource, digest


IDENTITY = (1.0, 0.0, 0.0, 0.0, 1.0, 0.0, 0.0, 0.0, 1.0)
ZERO = (0.0, 0.0, 0.0)


def gl(point):
    x, y, z = point
    return x, z, -y


def add(left, right):
    return tuple(a + b for a, b in zip(left, right, strict=True))


def influence_frames(raw, source_meshes):
    require(raw[:4] == b"JIRF" and struct.unpack_from("<I", raw, 4)[0] == len(raw) - 8,
            "Original model container extent differs")
    at = 12 if raw[8:12] == b"IDXM" else 8
    payloads = []
    while at < len(raw):
        tag, length = struct.unpack_from("<4sI", raw, at)
        end = at + 8 + length
        require(end <= len(raw), "Truncated original model chunk")
        if tag == b"INFL":
            payloads.append(raw[at+8:end])
        at = end
    require(len(payloads) == 1, "The source must have one INFL chunk")
    data = payloads[0]
    cursor = 0

    def take(fields):
        nonlocal cursor
        size = struct.calcsize(fields)
        require(cursor + size <= len(data), "Truncated original INFL fields")
        result = struct.unpack_from(fields, data, cursor)
        cursor += size
        return result

    def text():
        length, = take("<I")
        require(length <= 256, "Invalid INFL bone name extent")
        return take(f"<{length}s")[0].rstrip(b"\0").decode("ascii")

    require(take("<II") == (100, 3), "Expected the original three-bone INFL v100")
    bones, world, ownership = [], {"": ZERO}, [{} for _ in source_meshes]
    largest_error = 0.0
    for bone in range(3):
        name, parent = text(), text()
        fields = take("<12f")
        require(name and name not in world and parent in world and fields[3:] == IDENTITY and
                all(map(math.isfinite, fields)), "Unsupported original INFL bind frame")
        position = fields[:3]
        world[name] = add(world[parent], position)
        parent_index = next((i for i, row in enumerate(bones) if row["name"] == parent), -1)
        bones.append({"name": name, "parent": parent_index, "translation": position, "quaternion": [0, 0, 0, 1]})
        require(take("<I") == (len(source_meshes),), "INFL material chunk count differs")
        for index, mesh in enumerate(source_meshes):
            group, count = take("<II")
            vertices = mesh["geom"]["positions"]
            require(group == mesh["id"] and count <= len(vertices), "Unknown source influence group")
            for _ in range(count):
                vertex, weight, x, y, z = take("<I4f")
                require(vertex < len(vertices) and vertex not in ownership[index] and weight == 1.0 and
                        all(map(math.isfinite, (x, y, z))), "Expected one exact full-weight influence per vertex")
                local = x, y, z
                error = math.dist(add(world[name], local), vertices[vertex])
                largest_error = max(error, largest_error)
                ownership[index][vertex] = bone, local
    require(cursor == len(data) and all(len(owner) == mesh["geom"]["n_verts"]
            for mesh, owner in zip(source_meshes, ownership, strict=True)), "Incomplete INFL source vertex coverage")
    require(largest_error <= 2e-6, "The INFL bind does not reconstruct source positions within binary32 rounding")
    return bones, ownership, largest_error, pin(data)


def project(raw, clip_data, model, converter, source_materials):
    parsed = parse_jirf(raw)
    source = parsed["meshes"]
    bones, owner, error, influence = influence_frames(raw, source)
    clip = Kin(clip_data)
    frame0 = clip.frames[0]
    require(set(frame0) == {bone["name"] for bone in bones} and len(clip.frames) == clip.info["frames"] and
            all(frame.keys() == frame0.keys() for frame in clip.frames), "KIN and INFL owners differ")
    require(all(frame0[bone["name"]] == (tuple(bone["translation"]), tuple(bone["quaternion"])) for bone in bones),
            "The original KIN first pose does not match the INFL bind")
    parts = []
    for index, mesh in enumerate(flatten_mesh(parsed, model)):
        material = source_materials[index]
        vertices = mesh["verts"]
        triangles = defaultdict(list)
        for ordinal in range(0, len(mesh["indices"]), 3):
            corners = mesh["indices"][ordinal:ordinal+3]
            same = {owner[index][corner][0] for corner in corners}
            require(len(same) == 1, "Source triangle spans non-rigid bone owners")
            triangles[same.pop()].append((ordinal // 3, corners))
        for bone, faces in sorted(triangles.items()):
            referenced = sorted(vertex for vertex, value in owner[index].items() if value[0] == bone)
            vertex_map = {vertex: new for new, vertex in enumerate(referenced)}
            output_vertices = [(*gl(owner[index][vertex][1]), *gl(vertices[vertex][3:6]), *vertices[vertex][6:8])
                               for vertex in referenced]
            indices = [vertex_map[vertex] for _, face in faces for vertex in face]
            name = f"{mesh['name']}/{bones[bone]['name']}"
            parts.append({"meshId": len(converter.meshes), "name": name, "boneIndex": bone,
                          "sourceChunk": source[index]["id"], "sourceMaterialId": material,
                          "sourceVertices": referenced, "sourceTriangles": [original for original, _ in faces]})
            converter.meshes.append((name, output_vertices, indices, material))
        require(set(triangles) == {value[0] for value in owner[index].values()},
                "An original vertex belongs to a bone with no draw triangles")
    return {"sourceMesh": pin(raw), "influence": influence, "clip": pin(clip_data),
            "frames": len(clip.frames), "fps": clip.info["fps"], "bones": bones, "parts": parts,
            "maximumBindPositionErrorM": error, "attachments": attachment_rows(parsed)}


def prepare(cache, component, static, output):
    require(component in {"truck", "chair"} and not output.exists() and
            not output.resolve().is_relative_to(cache.resolve()), "Use a fresh private rig output")
    key, _, filename, sha = SOURCES[component]
    archive = cache / filename
    require(digest(archive.read_bytes()) == sha, "Original rigid component archive changed")
    data = (static / "geometry.json").read_bytes()
    receipt = json.loads(data)
    require(tuple(receipt["kuid"]) == key and receipt["sourceArchive"]["sha256"] == sha,
            "The prepared rigid component needs its own static and material bank")
    errors = []
    options = list(scan_cdp(archive, errors))
    require(not errors and len(options) == 1 and options[0].key == key, "Wrong rigid component archive")
    with TemporaryDirectory(prefix=".daylight-rig-", dir=output.parent) as temp:
        root = Path(temp)
        asset = PreparedSource(options[0], root / "input")
        require(pin(asset.read("config.chump")) == receipt["sourceConfig"], "Original rigid config changed")
        stage = root / "rig"
        stage.mkdir()
        converter = Conversion(root / "input")
        projected = {}
        for name, clip in receipt["clips"].items():
            member = receipt["slots"][name]["sourceMesh"]
            raw = asset.read(member)
            original = receipt["models"][member]
            clip_data = asset.read(clip["member"])
            require(pin(raw) == original["sourcePin"] and clip_data == (static / clip["file"]).read_bytes(),
                    "Original component mesh or KIN changed")
            material_ids = [receipt["meshComparison"][part["meshId"]]["materialId"] for part in original["parts"]]
            projected[name] = project(raw, clip_data, f"daylight/{component}/{name}", converter, material_ids)
        mesh = stage / "meshes.bin"
        converter.mesh_file(mesh)
        rig = {"schema": "trainzlab-daylight-rigid-influences/1", "kuid": key,
               "baseGeometry": pin(data), "meshes": pin(mesh.read_bytes()), "rigs": projected}
        write_json(stage / "rig.json", rig)
        stage.rename(output)
    return rig


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("cache", type=Path)
    parser.add_argument("component", choices=("truck", "chair"))
    parser.add_argument("static", type=Path)
    parser.add_argument("out", type=Path)
    args = parser.parse_args()
    result = prepare(args.cache, args.component, args.static, args.out)
    print(f"Projected {sum(len(row['parts']) for row in result['rigs'].values())} complete rigid parts.")
