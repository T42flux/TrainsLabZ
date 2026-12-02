"""Compose all authored chair mounts using the verified Classic-selected providers."""

import argparse
import json
from pathlib import Path
from tempfile import TemporaryDirectory

from import_local_kuid98 import Conversion, config_key, dependency_keys, write_json
from prepare_older_highland_daylight_tender98 import pin, require
from prepare_powered_vehicle98 import digest
from stage_older_highland_daylight_animation98 import CHAIR, PINS, link_verified, read_bank


RESOLVER_SHA = "0c9fa3d9873dc6594f2cfc7e1fbafe9b82c77ac850c976dda0a8d004ed65b144"
BASE_SHA = "f9ed1c1baf5bbe7434544d22ae69a4825adf9f07b0c4b63bf5ad8d25865a5b44"
PHYSICAL = {
    (648132, 100204, 1): ("coupler", "7dad4c342be90ba8242237baead396bf18722eb8f85bd3bc5b7f5265257f3367"),
    (648132, 100577, 1): ("corridor", "b1091bd2f2e7558b00a94f317ad0987a177dd3c383d2b4cfaa62d125f2e01ca0"),
}


def title(key):
    return ":".join(map(str, key))


def load(path, expected):
    raw = path.read_bytes()
    require(digest(raw) == expected, f"Exact source changed: {path.name}")
    return json.loads(raw)


def selection(path):
    source = load(path, RESOLVER_SHA)
    require(source["originalPositiveControl"]["nativeResource"] == [44179, 60013, 0],
            "Classic resolver control did not return the installed Coal resource")
    result = {}
    for row in source["lookups"]:
        requested, physical = tuple(row["requested"]), tuple(row["physical"])
        indexed, factory = row["candidateRows"]
        require(physical[:2] == requested[:2] and requested[2] == 0 and physical[2] == 1 and
                row["worker"]["status"] == "executed" and row["worker"]["r0"] and
                row["original"]["nativeRevisedQuery"] == list(physical) and indexed["call"] == "resolved-index-row" and
                indexed["record"]["archiveName"]["text"].endswith("/kuid2 " + " ".join(map(str, physical))) and
                factory["call"] == "spec-factory", "Original resolver did not select the exact physical dependency")
        available = dependency_keys({physical}, [])
        require(requested in available and physical in available and (*physical[:2], 2) not in available,
                "Current base dependency availability differs")
        result[requested] = row
    require(len(result) == 5, "Expected all five verified original selections")
    chair, = (entry for entry in source["authoredBodyFields"] if title(entry["kuid"]) == CHAIR)
    return result, chair


def compose(base, chair_source, provider_root, resolver, output):
    require(not output.exists(), "Use a fresh private composition destination")
    prior = load(base / "receipt.json", BASE_SHA)
    chair = load(chair_source / "geometry.json", PINS[CHAIR])
    decisions, authored = selection(resolver)
    require(chair["sourceConfig"]["sha256"] == authored["configSha256"], "Exact chair config identity differs")
    raw_wires = {row["path"]: row for row in authored["requests"]}
    base_catalogue = base / "catalog"
    animation = load(base_catalogue / "vehicle_animation_resources.json", prior["ordinaryAnimationCatalogue"]["sha256"])
    mesh_slots = load(base_catalogue / "vehicle_mesh_slots.json", prior["meshSlots"]["sha256"])
    materials = load(base_catalogue / "materials.json", prior["materials"]["sha256"])["materials"]
    vehicle, = animation["vehicles"]
    require(vehicle["kuid"] == CHAIR and len(vehicle["bogies"]) == 2, "Wrong existing chair animation fixture")
    body_mounts = chair["models"][chair["slots"]["default"]["sourceMesh"]]["attachments"]
    with TemporaryDirectory(prefix=".daylight-mounts-", dir=output.parent) as work:
        stage = Path(work) / "fixture"
        catalog = stage / "catalog"
        (catalog / "textures").mkdir(parents=True)
        (catalog / "kin").mkdir()
        converter = Conversion(catalog)
        for name, vertices, indices, material, _ in read_bank(base_catalogue, prior["meshBank"]):
            converter.meshes.append((name, vertices, indices, material))
        for item in (base_catalogue / "textures").iterdir():
            link_verified(item, catalog / "textures" / item.name, item.stem)
        for row in animation["animations"].values():
            link_verified(base_catalogue / row["file"], catalog / row["file"], row["sha256"])
        models = {}
        tangent_bytes = bytearray()
        tangent_rows = []
        bindings = []

        for ordinal in (2, 3, 4):
            source = chair["originalBogies"][str(ordinal)]
            requested = config_key(source["bogey"])
            wire = raw_wires[f"bogeys/{ordinal}/bogey"]
            require(tuple(wire["requested"]) == requested and wire["tag"] == 13,
                    "Chair native bogie wire does not match its prepared slot")
            decision = decisions[requested]
            physical = tuple(decision["physical"])
            component, expected = PHYSICAL[physical]
            directory = provider_root / f"r626-daylight-{component}-verified"
            key = title(physical) + "/default"
            if key not in models:
                data = load(directory / "geometry.json", expected)
                require(tuple(data["kuid"]) == physical and data["kind"] == "bogey" and not data["requiredDependencies"] and
                        data["sourceArchive"]["sha256"] == decision["archiveSha256"] and
                        data["sourceConfig"]["sha256"] == decision["configSha256"], "Prepared geometry is not the original selected provider")
                material_start = len(materials)
                materials.extend(dict(item, id=item["id"] + material_start) for item in data["materials"])
                default = data["slots"]["default"]["sourceMesh"]
                geometry = data["models"][default]
                clip = data["clips"].get("default")
                animation["models"][key] = {
                    "source": default, "sha256": geometry["sourcePin"]["sha256"], "bones": clip["bones"] if clip else [],
                    "attachments": [{"name": row["name"], "position": row["positionTrainz"],
                                     "orientation": row["orientationTrainz"]} for row in geometry["attachments"]]}
                if clip is not None:
                    require(data["animationDistanceM"] == 0, "Accessory animation gained a running distance")
                    filename = f"kin/{clip['sha256']}.kin"
                    link_verified(directory / clip["file"], catalog / filename, clip["sha256"])
                    animation["animations"][key] = {**{field: clip[field] for field in ("sha256", "frames", "fps")},
                                                     "file": filename}
                mesh_data = read_bank(directory, data["meshes"])
                local_tangents = b""
                if tangent_pin := data.get("bumpTangents"):
                    local_tangents = (directory / "bump_tangents.bin").read_bytes()
                    require(pin(local_tangents) == tangent_pin, "Selected source tangent bank changed")
                models[key] = []
                for part in geometry["parts"]:
                    name, vertices, indices, material, sha = mesh_data[part["meshId"]]
                    mesh_id = len(converter.meshes)
                    converter.meshes.append((name, vertices, indices, material + material_start))
                    models[key].append((mesh_id, part["parent"], sha))
                    for texture in part["checkedTextures"]:
                        image = Path(texture["texture"]).name
                        link_verified(directory / "textures" / image, catalog / "textures" / image, texture["sha256"])
                    if bump := part.get("bumpTangents"):
                        source_offset, count = bump["offset"], bump["count"]
                        tangent_words = local_tangents[source_offset:source_offset + count * 12]
                        require(count == len(vertices) and digest(tangent_words) == bump["sha256"],
                                "Selected source tangent slice changed")
                        tangent_rows.append({"meshId": mesh_id, "offset": len(tangent_bytes), "count": count,
                                             "sha256": bump["sha256"]})
                        tangent_bytes.extend(tangent_words)
            indices = []
            for local, (mesh_id, parent, sha) in enumerate(models[key]):
                index = len(vehicle["parts"])
                vehicle["parts"].append({"ordinal": index, "meshId": mesh_id, "name": f"bogey{ordinal}_{local}",
                                         "bogey": True, "bogieOrdinal": ordinal, "model": key,
                                         "parent": parent, "sourceGeometrySha256": sha})
                indices.append(index)
            vehicle["bogies"].append({"ordinal": ordinal, "sourceAsset": title(physical), "animation": None,
                                      "directDrive": 0, "animationDistance": None, "parts": indices})
            attach, = (row for row in body_mounts if row["name"] == f"a.bog{ordinal}")
            bindings.append({"ordinal": ordinal, "request": wire, "selectedProvider": physical,
                             "selectedConfigSha256": decision["configSha256"], "source": source, **attach})

        bank = catalog / "meshes.bin"
        converter.mesh_file(bank)
        write_json(catalog / "vehicle_animation_resources.json", animation)
        animation_pin = pin((catalog / "vehicle_animation_resources.json").read_bytes())
        mesh_slots["animationCatalogueSha256"] = animation_pin["sha256"]
        write_json(catalog / "vehicle_mesh_slots.json", mesh_slots)
        write_json(catalog / "materials.json", {"materials": materials})
        (catalog / "bump_tangents.bin").write_bytes(tangent_bytes)
        all_mounts = prior["availableMounts"] + bindings
        write_json(stage / "receipt.json", {**prior,
                   "schema": "trainzlab-daylight-chair-physical-component/1", "parentFixtureSha256": BASE_SHA,
                   "originalSelectionSha256": RESOLVER_SHA, "availableMounts": all_mounts, "unsupportedMounts": {},
                   "providerChoices": bindings, "completePhysicalMounts": True,
                   "ordinaryAnimationCatalogue": animation_pin, "meshBank": pin(bank.read_bytes()),
                   "materials": pin((catalog / "materials.json").read_bytes()),
                   "meshSlots": pin((catalog / "vehicle_mesh_slots.json").read_bytes()),
                   "tangents": {"bank": pin(tangent_bytes), "parts": tangent_rows},
                   "pendingAccessoryAnimation": "The coupler retains its zero-distance source clip. Its original trigger is unverified.",
                   "fullTraincarAdmitted": False})
        stage.rename(output)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for argument in ("base", "chair_source", "provider_root", "resolver", "output"):
        parser.add_argument(argument, type=Path)
    args = parser.parse_args()
    compose(args.base, args.chair_source, args.provider_root, args.resolver, args.output)
