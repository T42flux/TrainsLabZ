"""Stage a private ordinary animation catalogue for exact available Daylight components."""

import argparse
import io
import json
import math
import os
from pathlib import Path
import struct
from tempfile import TemporaryDirectory

from import_local_kuid98 import Conversion, write_json
from prepare_older_highland_daylight_tender98 import pin, require
from prepare_powered_vehicle98 import digest


CHAIR = "648132:100583:3"
TRUCK = "648132:100575:0"
PINS = {
    CHAIR: "8712b1c9810d17e4b49e461ec309fab71165ed7774dde55703de055abf7a5866",
    TRUCK: "6f42e90b19bde85f5d942d963a7c59cb8e874e0cd4f7f47fac6b9ec1b1fb1364",
}
RIG_PINS = {
    CHAIR: "9c178b011e2f31f0eca62af941292302cd782c1591395cbc2dc2533b2bc6f01c",
    TRUCK: "c06d9d1b804f3f42841a9c7818e2ddc9d9b36e27b455dca7282a7498ef9c3d89",
}


def read_bank(root, expected):
    raw = (root / "meshes.bin").read_bytes()
    require(pin(raw) == expected, "Prepared mesh bytes changed")
    stream = io.BytesIO(raw)
    magic, version, count = struct.unpack("<4sII", stream.read(12))
    require((magic, version) == (b"TLCM", 1) and 0 < count <= 32, "Unexpected prepared mesh bank")
    meshes = []
    for i in range(count):
        vertices, indices, material = struct.unpack("<III", stream.read(12))
        require(vertices > 0 and indices > 0 and indices % 3 == 0 and
                32 * vertices + 4 * indices + 4 <= len(raw) - stream.tell(), "Bad prepared mesh extent")
        words = stream.read(32 * vertices + 4 * indices)
        require(struct.unpack("<I", stream.read(4))[0] == i, "Prepared mesh name order changed")
        points = list(struct.iter_unpack("<8f", words[:32 * vertices]))
        corners = struct.unpack(f"<{indices}I", words[32 * vertices:])
        require(max(corners) < vertices and all(map(math.isfinite, (word for point in points for word in point))),
                "Invalid prepared mesh words")
        meshes.append((points, corners, material, digest(words)))
    require(struct.unpack("<I", stream.read(4))[0] == count, "Prepared mesh name count differs")
    names = [stream.read(struct.unpack("<I", stream.read(4))[0]).decode() for _ in meshes]
    require(not stream.read(1), "Prepared mesh trailer differs")
    return [(name, *mesh) for name, mesh in zip(names, meshes, strict=True)]


def read_component(static, rig, key):
    source = (static / "geometry.json").read_bytes()
    influence = (rig / "rig.json").read_bytes()
    require(digest(source) == PINS[key] and digest(influence) == RIG_PINS[key], "Exact Daylight source pins changed")
    row = json.loads(source)
    shaped = json.loads(influence)
    require(shaped["baseGeometry"] == pin(source), "Rigid mesh bank belongs to another body")
    return row, shaped, read_bank(static, row["meshes"]), read_bank(rig, shaped["meshes"])


def link_verified(source, output, expected):
    require(not source.is_symlink() and digest(source.read_bytes()) == expected, "Prepared source member changed")
    if output.exists():
        require(digest(output.read_bytes()) == expected, "Different source content shares a prepared filename")
        return
    try:
        os.link(source, output)
    except OSError:
        output.write_bytes(source.read_bytes())
    require(digest(output.read_bytes()) == expected, "Private publication member changed")


def prepare(chair_root, chair_rig, truck_root, truck_rig, output):
    require(not output.exists(), "Use a fresh private fixture directory")
    chair, doors, chair_mesh, door_mesh = read_component(chair_root, chair_rig, CHAIR)
    truck, wheels, _, wheel_mesh = read_component(truck_root, truck_rig, TRUCK)
    require(tuple(chair["originalBogies"]) == ("0", "1", "2", "3", "4"), "Exact chair mount slots differ")
    body_slot = chair["slots"]["default"]["sourceMesh"]
    body = chair["models"][body_slot]
    with TemporaryDirectory(prefix=".daylight-animation-", dir=output.parent) as folder:
        stage = Path(folder) / "fixture"
        catalog = stage / "catalog"
        (catalog / "kin").mkdir(parents=True)
        (catalog / "textures").mkdir()
        converter = Conversion(catalog)
        models, animations, parts, bogies, slots, mounts = {}, {}, [], [], [], []
        materials = chair["materials"] + [dict(row, id=row["id"] + len(chair["materials"])) for row in truck["materials"]]

        def copy_part(mesh, material_offset):
            name, vertices, indices, material, sha = mesh
            require(0 <= material + material_offset < len(materials), "Prepared material owner is out of range")
            index = len(converter.meshes)
            converter.meshes.append((name, vertices, indices, material + material_offset))
            return index, name, sha

        def frame(row):
            return {"name": row["name"], "position": row["positionTrainz"], "orientation": row["orientationTrainz"]}

        def add(mesh, model, parent=None, bogie=-1):
            index, name, sha = mesh
            ordinal = len(parts)
            parts.append({"ordinal": ordinal, "meshId": index, "name": name, "model": model,
                          "bogey": bogie >= 0, "bogieOrdinal": bogie, "parent": parent, "sourceGeometrySha256": sha})
            return ordinal

        def clip(key, description, source, source_root):
            require(source["sha256"] == description["clip"]["sha256"], "Exact source KIN changed")
            relative = f"kin/{source['sha256']}.kin"
            link_verified(source_root / source["file"], catalog / relative, source["sha256"])
            animations[key] = {"file": relative, "sha256": source["sha256"],
                               "frames": description["frames"], "fps": description["fps"]}

        body_key = CHAIR + "/default"
        models[body_key] = {"source": body_slot, "sha256": body["sourcePin"]["sha256"],
                            "bones": [], "attachments": [frame(item) for item in body["attachments"]]}
        for part in body["parts"]:
            add(copy_part(chair_mesh[part["meshId"]], 0), body_key)

        running = wheels["rigs"]["default"]
        truck_key = TRUCK + "/default"
        models[truck_key] = {"source": truck["slots"]["default"]["sourceMesh"], "sha256": running["sourceMesh"]["sha256"],
                             "bones": running["bones"], "attachments": [frame(item) for item in running["attachments"]]}
        clip(truck_key, running, truck["clips"]["default"], truck_root)
        truck_draws = [(copy_part(wheel_mesh[part["meshId"]], len(chair["materials"])),
                        running["bones"][part["boneIndex"]]["name"]) for part in running["parts"]]
        for ordinal in (0, 1):
            cfg = chair["originalBogies"][str(ordinal)]
            require(cfg["bogey"] == {"kuid": "648132:100575", "version": 0} and cfg["reversed"] == [0],
                    "Exact chair truck resource or reversal differs")
            indices = [add(mesh, truck_key, parent, ordinal) for mesh, parent in truck_draws]
            bogies.append({"ordinal": ordinal, "sourceAsset": TRUCK, "animation": truck_key,
                           "directDrive": 0, "animationDistance": truck["animationDistanceM"], "parts": indices})
            attachment, = (row for row in body["attachments"] if row["name"] == f"a.bog{ordinal}")
            mounts.append({"ordinal": ordinal, "source": cfg, **attachment})

        for slot, value in doors["rigs"].items():
            key = CHAIR + "/" + slot
            authored = chair["slots"][slot]["authored"]
            require(set(authored) == {"mesh", "auto-create", "anim"} and authored["auto-create"] == [1],
                    "Door configuration gained another source owner")
            models[key] = {"source": chair["slots"][slot]["sourceMesh"], "sha256": value["sourceMesh"]["sha256"],
                           "bones": value["bones"], "attachments": [frame(item) for item in value["attachments"]]}
            clip(key, value, chair["clips"][slot], chair_root)
            indices = [add(copy_part(door_mesh[part["meshId"]], 0), key, value["bones"][part["boneIndex"]]["name"])
                       for part in value["parts"]]
            slots.append({"name": slot, "model": key, "animation": key, "parts": indices,
                          "autoCreate": authored["auto-create"][0], "animationLoopSpeed": None,
                          "attachment": None, "attachmentName": None, "queues": []})

        for row, directory in ((chair, chair_root), (truck, truck_root)):
            for model in row["models"].values():
                for part in model["parts"]:
                    for source in part["checkedTextures"]:
                        filename = Path(source["texture"]).name
                        require(filename == source["sha256"] + ".png", "Non-content-addressed prepared texture")
                        link_verified(directory / "textures" / filename, catalog / "textures" / filename, source["sha256"])

        bank = catalog / "meshes.bin"
        converter.mesh_file(bank)
        animation = catalog / "vehicle_animation_resources.json"
        write_json(animation, {"schema": "trainzlab-original-vehicle-animation-resources/1", "models": models,
                               "animations": animations, "vehicles": [{"kuid": CHAIR, "parts": parts, "bogies": bogies}]})
        animation_pin = pin(animation.read_bytes())
        mesh_slots = catalog / "vehicle_mesh_slots.json"
        write_json(mesh_slots, {"schema": "trainzlab-original-vehicle-mesh-slots/1",
                               "animationCatalogueSha256": animation_pin["sha256"],
                               "vehicles": [{"kuid": CHAIR, "slots": slots}]})
        material_file = catalog / "materials.json"
        write_json(material_file, {"materials": materials})
        write_json(stage / "receipt.json", {
            "schema": "trainzlab-daylight-animation-component/1", "routeKuid": "946830:100004:0",
            "component": CHAIR, "ordinaryAnimationCatalogue": animation_pin, "meshSlots": pin(mesh_slots.read_bytes()),
            "meshBank": pin(bank.read_bytes()), "materials": pin(material_file.read_bytes()), "availableMounts": mounts,
            "sourceComponents": PINS, "sourceRigs": RIG_PINS, "unsupportedMounts":
                {slot: chair["originalBogies"][slot] for slot in ("2", "3", "4")},
            "otherExternalRequirements": {name: key for name, key in chair["requiredDependencies"].items()
                                           if key != [648132, 100575, 0]},
            "fullTraincarAdmitted": False,
        })
        stage.rename(output)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for argument in ("chair", "chair_rig", "truck", "truck_rig", "output"):
        parser.add_argument(argument, type=Path)
    args = parser.parse_args()
    prepare(args.chair, args.chair_rig, args.truck, args.truck_rig, args.output)
