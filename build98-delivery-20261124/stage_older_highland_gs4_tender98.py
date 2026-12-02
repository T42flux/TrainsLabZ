"""Compose the exact GS-4 tender's declared physical mount in the existing vehicle formats."""

import argparse
from pathlib import Path
from tempfile import TemporaryDirectory

from import_local_kuid98 import Conversion, write_json
from prepare_older_highland_daylight_tender98 import pin, require
from stage_older_highland_daylight_animation98 import link_verified, read_bank
from stage_older_highland_daylight_chair_mounts98 import RESOLVER_SHA, load, selection, title


TENDER = (591356, 100075, 0)
REQUESTED = (59906, 50014, 0)
PHYSICAL = (59906, 50014, 1)
BODY_SHA = "16fcee16a3a5819107f620e01b6d95e7a791cfe89d1e0eb04d3ef4937c5d94f0"
BOGIE_SHA = "9ae1361f41a904ae74456b297024b5a444549404383b21775a5436c195244d9f"


def compose(tender, bogie, resolver, output):
    require(not output.exists(), "Use a fresh private tender destination")
    body = load(tender / "geometry.json", BODY_SHA)
    running = load(bogie / "geometry.json", BOGIE_SHA)
    choices, _ = selection(resolver)
    chosen = choices[REQUESTED]
    original = load(resolver, RESOLVER_SHA)
    input_row, = (row for row in original["authoredBodyFields"] if tuple(row["kuid"]) == TENDER)
    requested, = input_row["requests"]
    require(tuple(requested["requested"]) == REQUESTED and requested["tag"] == 13 and
            requested["path"] == "bogeys/0/bogey" and body["sourceConfig"]["sha256"] == input_row["configSha256"],
            "The original tender does not declare exactly the retained slot")
    require(body["requiredBogie"] == {"slot": 0, "kuid": list(REQUESTED), "reversed": 0, "attachment": "a.bog0"} and
            tuple(body["kuid"]) == TENDER and tuple(running["kuid"]) == tuple(chosen["physical"]) == PHYSICAL and
            running["sourceConfig"]["sha256"] == chosen["configSha256"] and
            running["sourceArchive"]["sha256"] == chosen["archiveSha256"] and running["requiredDependencies"] == {} and
            running["clips"] == {}, "Tender or selected bogie differs from the original configuration")
    with TemporaryDirectory(prefix=".gs4-tender-", dir=output.parent) as work:
        stage = Path(work) / "fixture"
        catalog = stage / "catalog"
        (catalog / "textures").mkdir(parents=True)
        converter = Conversion(catalog)
        materials, slots, models, parts = [], [], {}, []

        def component(owner, directory, identity, bank_pin, source_slots, is_bogie):
            bank = read_bank(directory, bank_pin)
            material_offset, mesh_offset = len(materials), len(converter.meshes)
            materials.extend(dict(row, id=row["id"] + material_offset) for row in owner["materials"])
            for name, vertices, indices, material, _ in bank:
                converter.meshes.append((name, vertices, indices, material + material_offset))
            for slot, model, auto_create in source_slots:
                key = title(identity) + "/" + slot
                models[key] = {"source": model["sourceMesh"], "sha256": model["sourcePin"]["sha256"], "bones": [],
                               "attachments": [{"name": row["name"], "position": row["positionTrainz"],
                                                "orientation": row["orientationTrainz"]}
                                               for row in model["attachments"]]}
                local = [part["meshId"] for part in model["parts"]]
                slots.append({"model": key, "partOwner": title(identity), "slot": slot,
                              "autoCreate": auto_create, "meshes": [mesh_offset + mesh for mesh in local]})
                for part in model["parts"]:
                    require(part["parent"] is None, "This tender requires a further body skeleton binding")
                    for texture in part["checkedTextures"]:
                        name = Path(texture["texture"]).name
                        link_verified(directory / "textures" / name, catalog / "textures" / name, texture["sha256"])
                if slot != "default":
                    continue
                require(auto_create == 1, "Unexpected default slot activation")
                for mesh in local:
                    parts.append({"ordinal": len(parts), "meshId": mesh_offset + mesh,
                                  "name": f"bogey0_{mesh}" if is_bogie else f"body_{mesh}", "bogey": is_bogie,
                                  "bogieOrdinal": 0 if is_bogie else -1, "model": key, "parent": None,
                                  "sourceGeometrySha256": bank[mesh][4]})

        component(body, tender, TENDER, body["meshes"],
                  [(slot, model, model["autoCreate"]) for slot, model in body["meshTable"].items()], False)
        component(running, bogie, PHYSICAL, running["meshes"],
                  [(slot, {"sourceMesh": declared["sourceMesh"], **running["models"][declared["sourceMesh"]]},
                    declared["authored"].get("auto-create", [None])[0]) for slot, declared in running["slots"].items()],
                  True)
        track_parts = [part["ordinal"] for part in parts if part["bogey"]]
        mount, = (row for row in body["meshTable"]["default"]["attachments"] if row["name"] == "a.bog0")
        retained, = (row for row in body["meshTable"]["default"]["attachments"] if row["name"] == "a.bog1")
        write_json(catalog / "vehicle_animation_resources.json", {
            "schema": "trainzlab-original-vehicle-animation-resources/1", "models": models, "animations": {},
            "vehicles": [{"kuid": title(TENDER), "parts": parts,
                          "bogies": [{"ordinal": 0, "sourceAsset": title(PHYSICAL), "animation": None,
                                      "directDrive": 0, "animationDistance": None, "parts": track_parts}]}]})
        converter.mesh_file(catalog / "meshes.bin")
        write_json(catalog / "materials.json", {"materials": materials})
        write_json(stage / "receipt.json", {
            "schema": "trainzlab-daylight-tender-physical-component/1", "routeKuid": "946830:100004:0",
            "kuid": TENDER, "rawRequest": requested, "selectedProvider": PHYSICAL, "mount": mount,
            "unboundBodyAttachment": retained, "reversed": body["requiredBogie"]["reversed"],
            "originalSelectorSha256": RESOLVER_SHA, "bodyGeometrySha256": BODY_SHA, "bogieGeometrySha256": BOGIE_SHA,
            "authoredMassKg": body["authoredMassKg"], "requiredEngineSpec": body["requiredEngineSpec"], "slots": slots,
            "files": {leaf: pin((catalog / leaf).read_bytes()) for leaf in
                       ("vehicle_animation_resources.json", "meshes.bin", "materials.json")},
            "fullTraincarAdmitted": False})
        stage.rename(output)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for arg in ("tender", "bogie", "resolver", "output"):
        parser.add_argument(arg, type=Path)
    opts = parser.parse_args()
    compose(opts.tender, opts.bogie, opts.resolver, opts.output)
