"""Project authored Classic vehicle diffuse, environment and normal-map bindings."""

import math
import struct

from prepare_local_vehicle98 import WagonConversion


def material_kind(name):
    return name.casefold().rsplit("m.", 1)[-1]


def material_gap(material):
    name = material["name"]
    bindings = material["textures"]
    kind = material_kind(name)
    if kind in ("onetex", "notex") and len(bindings) <= 1:
        return None
    if kind == "reflect":
        diffuse = [entry for entry in bindings if entry["type"] == 1]
        maps = [entry for entry in bindings if entry["type"] == 9]
        if (len(diffuse) == 1 and maps and all(math.isfinite(entry["amount"]) for entry in maps) and
                all(entry["type"] in (1, 9) or entry["type"] == 3 and entry["path"] == diffuse[0]["path"]
                    for entry in bindings)):
            return None
        return "unsupported reflective map roles"
    if kind == "tbumptex":
        return None if sorted(entry["type"] for entry in bindings) == [1, 8] else "missing diffuse/normal map pair"
    return "unsupported native material " + kind


class ClassicVehicleConversion(WagonConversion):
    def __init__(self, root):
        super().__init__(root)
        self.bump_bank = bytearray()

    def bind_vehicle_material(self, material, parent):
        source = material["authored"]
        kind = material_kind(source["name"])
        if kind not in ("reflect", "tbumptex"):
            return super().bind_vehicle_material(material, parent)
        if gap := material_gap(source):
            raise ValueError(f"{source['name']}: {gap}")
        bindings = source["textures"]
        last = {entry["type"]: entry for entry in bindings}
        diffuse = self.texture(last[1]["path"], parent)
        row = dict(name=material["name"], texture=diffuse, baseColor=material["color"],
                   doubleSided=material["doubleSided"], sourceBindings=bindings)
        if kind == "reflect":
            # Native 0x2d9d60 dispatches ordered MATL entries; the role-9 setters
            # at 0x9c37c8 / 0x9c37e8 replace the preceding environment slot.
            entry = last[9]
            row["finish"] = dict(texture=self.texture(entry["path"], parent), amount=entry["amount"],
                                 specular=source["specular"], shininess=source["shininess"])
        else:
            row["normalTexture"] = self.texture(last[8]["path"], parent)
        for stored in self.materials:
            if all(stored.get(key) == value for key, value in row.items()):
                return stored["id"]
        index = len(self.materials)
        self.materials.append(dict(id=index, **row))
        return index

    def mesh(self, asset, base, path, label, use_skeleton):
        parts, source, digest = super().mesh(asset, base, path, label, use_skeleton)
        for part, raw in zip(parts, source["meshes"], strict=True):
            if material_kind(raw["material"]["name"]) != "tbumptex":
                continue
            tangents = raw["geom"].get("tangents") or []
            index = part["meshId"]
            name, vertices, indices, material = self.meshes[index]
            if len(tangents) != len(vertices):
                raise ValueError(f"Originally bump-mapped part lacks vertex tangents: {name}")
            bad = {ordinal for ordinal, tangent in enumerate(tangents) if not all(map(math.isfinite, tangent))}
            if bad:
                retained_indices, dropped = [], []
                for offset in range(0, len(indices), 3):
                    triangle = indices[offset:offset + 3]
                    if not bad.intersection(triangle):
                        retained_indices.extend(triangle)
                        continue
                    a, b, c = (vertices[i][:3] for i in triangle)
                    ab, ac = (tuple(y - x for x, y in zip(a, point)) for point in (b, c))
                    if any(ab[(k + 1) % 3] * ac[(k + 2) % 3] - ab[(k + 2) % 3] * ac[(k + 1) % 3] for k in range(3)):
                        raise ValueError(f"Drawable bump-mapped triangle has nonfinite original tangents: {name}")
                    dropped.append(triangle)
                keep = [i for i in range(len(vertices)) if i not in bad]
                remap = {old: new for new, old in enumerate(keep)}
                self.meshes[index] = (name, [vertices[i] for i in keep], [remap[i] for i in retained_indices], material)
                tangents = [tangents[i] for i in keep]
                part["sourceZeroAreaTriangles"] = dropped
            offset = len(self.bump_bank)
            for x, y, z in tangents:
                self.bump_bank.extend(struct.pack("<3f", x, z, -y))
            part["bumpTangents"] = dict(offset=offset, count=len(tangents))
        return parts, source, digest
