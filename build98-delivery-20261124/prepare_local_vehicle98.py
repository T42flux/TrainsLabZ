"""Prepare original wagon models and their native dependencies for local import."""

import argparse
from contextlib import ExitStack
from hashlib import sha256
import json
from pathlib import Path, PurePosixPath
import math
import re
import tempfile

from import_local_kuid98 import (
    Conversion, JaArchive, SOURCE_ERRORS, checked_key, config_key, flatten_mesh,
    folder_key, parse_jirf, project_classic_materials, read_config, rights_restricted, safe_member, scalar, write_json,
)
from import_local_stock98 import read_source, reject_link, source_record, vehicle_key, HEADER, SENTINEL
from classic_progressive_mesh98 import validate_progressive_model


def digest(data):
    return sha256(data).hexdigest()


def project_rigid_normal_triangles(vertices, indices, path):
    """Keep source order and record original triangles excluded from the drawable bank."""
    remap, kept = [], []
    for vertex in vertices:
        if any(map(math.isnan, vertex[3:6])):
            remap.append(-1)
        else:
            remap.append(len(kept))
            kept.append(vertex)

    projected, dropped = [], []
    for offset in range(0, len(indices), 3):
        triangle = indices[offset:offset + 3]
        mapped = [remap[index] for index in triangle]
        if -1 not in mapped:
            projected.extend(mapped)
            continue
        a, b, c = (vertices[index][:3] for index in triangle)
        if a != b and b != c and c != a:
            raise ValueError(f"Drawable rigid triangle has NaN original normals: {path}")
        dropped.append(triangle)
    if not projected:
        raise ValueError(f"Rigid geometry has no retained triangles: {path}")
    return kept, projected, dropped


def asset_label(key):
    return ":".join(map(str, key))


class Corpus:
    def __init__(self, archives, scope):
        self.assets = {}
        for path in archives:
            archive = scope.enter_context(JaArchive(path))
            roots = {}
            for record in archive.idx:
                parts = record["name"].replace("\\", "/").split("/")
                if len(parts) < 3 or (key := folder_key(parts[1])) is None:
                    continue
                roots.setdefault((key, parts[1]), []).append(record)
            for (key, root), rows in roots.items():
                if any(row["name"].lower().endswith("/config.chump") for row in rows):
                    self.assets.setdefault(key, []).append(Asset(path, archive, root, rows))

    def resolve(self, requested, *, allow_revision=False):
        chosen = requested
        if chosen not in self.assets and allow_revision and requested[2] == 0:
            matches = [key for key in self.assets if key[:2] == requested[:2]]
            if matches:
                chosen = max(matches, key=lambda key: key[2])
        options = self.assets.get(chosen, [])
        if len(options) != 1:
            raise ValueError(f"Expected one source for {asset_label(chosen)}, found {len(options)}")
        asset = options[0]
        cfg = read_config("config.chump", asset.read("config.chump"))
        if config_key(cfg["kuid"]) != chosen:
            raise ValueError("Original config and archive KUID differ")
        if rights_restricted(cfg):
            raise ValueError(f"Rights-restricted source: {asset_label(chosen)}")
        return asset, cfg, chosen


class Asset:
    def __init__(self, path, archive, root, rows):
        self.path = path
        self.archive = archive
        self.root = root
        self.rows = rows
        self.pins = {}
        self.files = None

    def members(self):
        if self.files is None:
            self.files = {}
            for row in self.rows:
                path = row["name"].replace("\\", "/").split("/", 2)[2]
                key = safe_member(path).as_posix().casefold()
                if key in self.files:
                    raise ValueError(f"Ambiguous source member: {row['name']}")
                self.files[key] = row
        return self.files

    def read(self, member):
        key = safe_member(member).as_posix().casefold()
        row = self.members()[key]
        if not 0 < row["unc"] <= 64 * 1024 * 1024:
            raise ValueError(f"Source file is outside its bounded size: {row['name']}")
        data, complete, _ = self.archive.get_data(row)
        if not complete or len(data) != row["unc"] or self.archive.check(row, data) is not True:
            raise ValueError(f"Source CRC differs: {row['name']}")
        self.pins[key] = {"entry": row["name"], "sha256": digest(data), "bytes": len(data)}
        return data

    def unpack(self, root):
        total = 0
        for name in self.members():
            if name.endswith(".tzarc"):
                continue
            data = self.read(name)
            total += len(data)
            if total > 128 * 1024 * 1024:
                raise ValueError("Original model payload is too large")
            path = root / name
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(data)


class WagonConversion(Conversion):
    def __init__(self, root):
        super().__init__(root)
        self.payloads = self.files

    def bind_vehicle_material(self, material, parent):
        textures = material["textures"]
        kind = material["name"].lower().rsplit("m.", 1)[-1]
        if len(textures) > 1 or kind not in ("onetex", "notex"):
            raise ValueError(f"Source material requires a different renderer binding: {material['name']}")
        texture = self.texture(textures[0] if textures else None, parent)
        return self.add_material(material["name"], texture, material["color"], material["doubleSided"])

    def source_vehicle_vertices(self, path, mesh):
        return mesh["verts"]

    def mesh(self, asset, base, path, label, use_skeleton):
        from build55_crossing_anim import im_bind_poses

        original = asset.read(path)
        if path.casefold().endswith(".pm"):
            validate_progressive_model(original, path)
        parsed = project_classic_materials(parse_jirf(original))
        if any(any(raw["geom"].get(tag) for tag in ("weights", "influences")) for raw in parsed["meshes"]):
            raise ValueError(f"Skinned geometry requires an additional binding: {path}")
        bindings = im_bind_poses(original) if any(mesh["geom"].get("parent") for mesh in parsed["meshes"]) else {}
        if bindings and not use_skeleton:
            raise ValueError(f"Unexpected animated body skeleton: {path}")
        parts = []
        # The source asset's directory is the only texture lookup domain.
        self.files = {key[len(base.as_posix()) + 1:]: filename
                      for key, filename in self.payloads.items() if key.startswith(base.as_posix() + "/")}
        parent = PurePosixPath(path).parent
        texture_parent = "" if parent == PurePosixPath(".") else parent.as_posix()
        for chunk, mesh in zip(parsed["meshes"], flatten_mesh(parsed, label), strict=True):
            material = dict(mesh["material"], authored=chunk["material"])
            mid = self.bind_vehicle_material(material, texture_parent)
            verts = []
            vertex_parent = mesh["parent"]
            if vertex_parent is not None:
                translation, rotation = bindings[vertex_parent]
            for x, y, z, nx, ny, nz, u, v in self.source_vehicle_vertices(path, mesh):
                # Rigid geometry remains relative to its GEOM.parent. The
                # runtime publishes the same local rest/animated pose as stock.
                verts.append((x, z, -y, nx, nz, -ny, u, v))
            triangles = mesh["indices"]
            if (not verts or not triangles or len(triangles) % 3 or
                    not all(0 <= index < len(verts) for index in triangles)):
                raise ValueError(f"Invalid original vehicle geometry: {path}")
            part = {"meshId": len(self.meshes), "mesh": mesh["name"], "parent": vertex_parent}
            if not all(math.isfinite(p) for row in verts for p in row):
                if (vertex_parent is None or not path.casefold().endswith(".im") or chunk["geom"].get("tangents") or
                        any(not all(map(math.isfinite, row[:3] + row[6:])) or any(map(math.isinf, row[3:6]))
                            for row in verts)):
                    raise ValueError(f"Invalid original vehicle geometry: {path}")
                verts, triangles, dropped = project_rigid_normal_triangles(verts, triangles, path)
                part["sourceZeroAreaTriangles"] = dropped
            part["railyard"] = {field: chunk["material"][field] for field in
                                ("ambient", "diffuse", "emissive", "specular", "shininess", "opacity")}
            if vertex_parent is not None:
                part["restTrainz"] = {"position": translation.tolist(), "rotation": rotation.tolist()}
            parts.append(part)
            self.meshes.append((mesh["name"], verts, triangles, mid))
        if not parts:
            raise ValueError(f"No drawable source geometry in {path}")
        return parts, parsed, digest(original)


def gl(point):
    x, y, z = point
    return [x, z, -y]


def levels(asset, reference):
    reference = safe_member(reference).as_posix()
    if not reference.lower().endswith(".lm"):
        return [(None, reference)], None
    text = asset.read(reference + ".txt").decode("utf-8-sig")
    matches = list(re.finditer(r'mesh\s*\(\s*"([^"]+)"\s*\)\s*\{\s*name\s*=\s*"([^"]+)"\s*;\s*\}', text, re.I))
    rows = [(float(threshold), (PurePosixPath(reference).parent / member.replace("\\", "/")).as_posix())
            for threshold, member in (match.groups() for match in matches)]
    if (not rows or any(not math.isfinite(threshold) or threshold < 0 for threshold, _ in rows) or
            rows != sorted(rows) or len({threshold for threshold, _ in rows}) != len(rows)):
        raise ValueError("LOD thresholds must be unique and ordered in the authored file")
    lines = text[:matches[0].start()]
    fields = dict(re.findall(r"(\w+)\s*=\s*([^;]+);", lines))
    return rows, fields


def prepare(archives, donor, member, train, ordinal, key, game_assets, output):
    from build55_crossing_anim import Kin
    from build_vehicle_animation_resources74 import skeleton
    with ExitStack() as scope:
        corpus = Corpus(archives, scope)
        body, cfg, _ = corpus.resolve(key)
        if scalar(cfg, "kind") != "traincar" or int(scalar(cfg, "engine", 0)) != 0 or any(
                scalar(cfg, name, "") for name in ("script", "class", "interior", "hornsound", "enginesound", "pantograph", "light")):
            raise ValueError("This vehicle compiler accepts passive traincars with no custom script, cab or drive dependencies")
        if cfg.get("queues"):
            raise ValueError("This prepared format requires a traincar without authored product queues")
        slots = cfg["mesh-table"]
        if set(slots) - {"default", "shadow"} or scalar(slots["default"], "auto-create") != 1:
            raise ValueError("This passive traincar needs additional authored mesh-slot handling")
        if len(cfg["kuid-table"]) != 3:
            raise ValueError("The traincar declares additional dependencies")
        bogey_refs = [config_key(cfg[name]) for name in ("bogey", "bogey-1")]
        engine_ref = config_key(cfg["enginespec"])
        if {config_key(item) for item in cfg["kuid-table"].values()} != {*bogey_refs, engine_ref}:
            raise ValueError("The attachment dependencies differ from the source KUID table")
        mass = float(scalar(cfg, "mass"))
        if not math.isfinite(mass) or mass <= 0:
            raise ValueError("Positive authored vehicle mass is required")
        engine, engine_cfg, _ = corpus.resolve(engine_ref)
        engine_name = asset_label(engine_ref[:2])
        expected_engine = json.loads((game_assets / "physics/physics_catalog.json").read_bytes())["engines"][engine_name]
        if scalar(engine_cfg, "kind") != "engine" or digest(engine.read("config.chump")) != expected_engine.get("sha256"):
            raise ValueError("Installed enginespec and the exact authored dependency differ")
        dependencies = [corpus.resolve(ref, allow_revision=True) for ref in bogey_refs]

        original_donor, profile = read_source(donor, member)
        record = source_record(original_donor, profile, train)
        packed = (key[2] << 25) | (key[0] & 0x1ffffff)
        if vehicle_key(record, ordinal) != (key[1], packed):
            raise ValueError("The native donor does not contain the exact traincar revision")
        bank = HEADER + record + SENTINEL

        reject_link(output.parent)
        reject_link(output)
        output.parent.mkdir(parents=True, exist_ok=True)
        with tempfile.TemporaryDirectory(dir=output.parent, prefix=".prepare-vehicle-") as work:
            stage = Path(work) / "prepared"
            raw = stage / "original"
            stage.mkdir()
            labels = [("body", body), ("engine", engine)] + [(f"bogey-{i}", dep[0]) for i, dep in enumerate(dependencies)]
            for label, asset in labels:
                asset.unpack(raw / label)
            cv = WagonConversion(raw)
            body_levels, lm = levels(body, slots["default"]["mesh"])
            levels_out = []
            body_attachments = None
            for threshold, ref in body_levels:
                parts, parsed, model_sha = cv.mesh(body, PurePosixPath("body"), ref, f"{asset_label(key)}/body/{ref}", False)
                levels_out.append({"threshold": threshold, "sourceMeshSha256": model_sha, "source": ref, "parts": parts})
                body_attachments = {value["name"]: value for value in parsed["attachments"]}
            expected_attachments = ("a.limfront", "a.limback", "a.bog0", "a.bog1")
            if not all(name in body_attachments for name in expected_attachments):
                raise ValueError("Missing original coupler or bogey attachment")
            bogeys = []
            for i, (asset, cfg_bogey, bound_key) in enumerate(dependencies):
                table = cfg_bogey["mesh-table"]
                if scalar(cfg_bogey, "kind") != "bogey" or set(table) - {"default", "shadow"} or scalar(table["default"], "auto-create") != 1:
                    raise ValueError("Additional bogey mesh slots require their own bindings")
                parts, bogey_mesh, model_sha = cv.mesh(asset, PurePosixPath(f"bogey-{i}"), table["default"]["mesh"], f"{asset_label(key)}/bogey/{i}", True)
                contacts = {point["name"]: point["position"] for point in bogey_mesh["attachments"]}
                ground = []
                while f"a.ground{len(ground)}" in contacts:
                    ground.append(contacts[f"a.ground{len(ground)}"])
                kin = Kin(asset.read("anim.kin"))
                animation_distance = float(scalar(cfg_bogey, "animdist"))
                if not math.isfinite(animation_distance) or animation_distance <= 0 or not kin.frames:
                    raise ValueError("Original bogey animation needs a positive source distance and frames")
                bound_bones = {part["parent"] for part in parts if part["parent"] is not None}
                if any(not bound_bones.issubset(frame) for frame in kin.frames):
                    raise ValueError("A rendered bogey bone is missing from the authored animation")
                attachment = body_attachments[f"a.bog{i}"]
                bogeys.append({"requested": list(bogey_refs[i]), "source": list(bound_key),
                               "attachmentGl": gl(attachment["position"]),
                               "orientationTrainz": attachment["orientation"],
                               "sourceMesh": table["default"]["mesh"], "sourceMeshSha256": model_sha,
                               "bones": skeleton(asset.read(table["default"]["mesh"])),
                               "groundTrainz": ground,
                               "parts": parts, "animation": "anim.kin",
                               "directDrive": int(scalar(cfg_bogey, "direct-drive", 0)),
                               "animationDistanceM": animation_distance, "animationFrames": len(kin.frames),
                               "animationSha256": asset.pins["anim.kin"]["sha256"]})
            front = gl(body_attachments["a.limfront"]["position"])
            rear = gl(body_attachments["a.limback"]["position"])
            if front[2] <= 0 or rear[2] >= 0:
                raise ValueError("Original coupler distances do not straddle the body origin")
            cv.mesh_file(stage / "meshes.bin")
            (stage / "textures").mkdir()
            for name, image in cv.images.items():
                (stage / "textures" / name).write_bytes(image)
            (stage / "donor.trc").write_bytes(bank)
            spec = {"schema": "trainzlab-local-vehicle-preparation/2", "kuid": list(key),
                    "name": scalar(cfg, "username"), "massKg": mass, "enginespec": list(engine_ref),
                    "origin": scalar(cfg, "origin", ""), "company": scalar(cfg, "company", ""),
                    "description": scalar(cfg, "description", ""),
                    "engineConfigSha256": expected_engine["sha256"], "materials": cv.materials,
                    "meshesSha256": digest((stage / "meshes.bin").read_bytes()),
                    "bodyLevels": levels_out, "lod": lm, "bogeys": bogeys,
                    "frontCouplerM": front[2], "rearCouplerM": -rear[2],
                    "sourceShadow": scalar(slots.get("shadow", {}), "mesh"),
                    "donor": {"sourceSha256": digest(original_donor), "member": member, "train": train,
                              "ordinal": ordinal, "bankSha256": digest(bank), "recordSha256": digest(record)},
                    "sources": {label: {"archive": asset.path.name, "directory": asset.root, "members": asset.pins}
                                for label, asset in labels}}
            write_json(stage / "vehicle.json", spec)
            if output.exists():
                from import_local_kuid98 import same_tree
                if not same_tree(stage, output):
                    raise ValueError("A different prepared vehicle already owns the destination")
            else:
                stage.rename(output)
            return spec


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--assets", required=True, type=Path)
    parser.add_argument("--archive", required=True, type=Path, action="append")
    parser.add_argument("--vehicle", required=True)
    parser.add_argument("--donor", required=True, type=Path)
    parser.add_argument("--entry")
    parser.add_argument("--train", required=True, type=int)
    parser.add_argument("--ordinal", required=True, type=int)
    parser.add_argument("--out", required=True, type=Path)
    args = parser.parse_args()
    try:
        key = checked_key(*map(int, args.vehicle.split(":")))
        result = prepare(args.archive, args.donor, args.entry, args.train, args.ordinal, key, args.assets, args.out)
    except SOURCE_ERRORS as error:
        parser.exit(2, f"Local vehicle preparation failed: {error}\n")
    print(json.dumps(dict(kuid=result["kuid"], name=result["name"], levels=len(result["bodyLevels"]),
                          bogeys=len(result["bogeys"]), bankSha256=result["donor"]["bankSha256"])))


if __name__ == "__main__":
    main()
