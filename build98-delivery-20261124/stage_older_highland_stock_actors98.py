"""Recover the exact older Highland stock signal and brick-house placements."""

import argparse
from collections import Counter
import json
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory

from prepare_legacy_highland_ground_r62298 import KUID, MAP
from prepare_older_highland_scenery_r62498 import OBS_SHA, actor_rows, compact, write_tlsp
from stage_highland_scene_preparation98 import digest, link, read, write
from build57_attachments import read_tlsp


HERE = Path(__file__).resolve().parent
SUPPLEMENT = Path("catalog/track-signals98")
KEYS = {"-12:24004": 2, "-12:24005": 2, "-1:110007": 11, "-1:568": 11}
RAIL_END = "-1:110007"
HOUSE = "-1:568"
CHANGES = ("scenery.bin", "scenery_assembly.json", "source_scenery.json", "source_attachments.json", "trackside_scripts.json")


def probe(dll, assets, result, plan, name, verify=False):
    output = result / f"{name}.json"
    command = ["pwsh", "-NoProfile", "-File", str(HERE / "probe_older_highland_stock_actors98.ps1"),
               "-PortDll", str(dll), "-AssetRoot", str(assets), "-Plan", str(plan), "-Output", str(output)]
    if verify:
        command.append("-Verify")
    log = result / f"{name}.log"
    with log.open("x", encoding="utf-8") as stream:
        completed = subprocess.run(command, stdout=stream, stderr=subprocess.STDOUT, timeout=50)
    if completed.returncode:
        raise RuntimeError("\n".join(log.read_text(encoding="utf-8", errors="replace").splitlines()[-14:]))
    return read(output)


def stage(preview, dll, output):
    if output.exists():
        raise FileExistsError("Choose a new private stock-actor preview")
    assets = preview / "TrainzResources"
    relative = Path("maps") / MAP
    source = assets / relative
    prior = read(preview / "receipt.json")
    stock = Path(read(assets / "manifest.json")["catalog"]).resolve().parent.parent
    obs = source / "native-source/route/mapfile.obs"
    if (prior["mapKuid"] != KUID or prior["privateOnly"] is not True or digest(obs) != OBS_SHA or
            prior["visualJunctions"] != 71 or prior["parts"] != 1527):
        raise ValueError("Expected the exact junction-ready older Highland preview")
    scenery = read(source / "source_scenery.json")
    attachments = read(source / "source_attachments.json")
    registry = read(source / "trackside_scripts.json")
    assembly = read(source / "scenery_assembly.json")
    stock_house = read(stock / "maps/new-route/scenery_assembly.json")["assets"][HOUSE]
    if (stock_house["archive"] != "builtin\\mobile-1.ja" or stock_house["directory"] != "hash-3A/kuid _1 568" or
            stock_house["nightMode"] != "home" or [(row["meshId"], row["nightMesh"]) for row in stock_house["meshes"]] !=
            [(142, False), (141, True)]):
        raise ValueError("The exact stock house day/night owners differ")
    assembly["assets"][HOUSE] = stock_house
    raw = {row["recordId"]: row for row in actor_rows(obs.read_bytes())}
    missing = {row["recordId"]: row for row in scenery["records"] if not row["placementIndices"] and row["kuid"] in KEYS}
    source_mounts = {row["recordOffset"]: row for row in attachments["instances"]}
    plan = {"mounts": [], "houses": []}
    counts = {key: 0 for key in KEYS}
    scripts = {}
    for actor, record in missing.items():
        key, source_actor = record["kuid"], raw[actor]
        if source_actor["kuid"] != key + ":127" or source_actor["tag"] != record["tag"]:
            raise ValueError(f"Original actor owner differs for {actor}")
        counts[key] += 1
        if key == HOUSE:
            if source_actor["tag"] != "JBOm" or not source_actor["canUseYawOnly"]:
                raise ValueError(f"The original house {actor} needs an unreviewed class or pose")
            plan["houses"].append(dict(actor=actor, position=source_actor["position"], yaw=source_actor["yaw"]))
            continue
        mount = source_mounts[record["recordOffset"]]
        model = prior["models"].get(key + ":127/bOgs")
        plan["mounts"].append(dict(actor=actor, kuid=key, handle=mount["handle"], distance=mount["distance"],
                                   forward=mount["forward"], offset=model["trackside"] if model else 0,
                                   meshes=model["meshes"] if model else []))
        if model and key not in scripts:
            donor = next(row for row in registry["objects"] if row.get("asset", {}).get("kuid") == key)
            scripts[key] = {name: donor[name] for name in ("kind", "class", "asset", "script", "native_slots") if name in donor}
    if counts != KEYS:
        raise ValueError("Exact older stock actor occurrence census differs")
    with TemporaryDirectory(dir=output.parent, prefix=".older-highland-stock-") as scratch:
        work = Path(scratch)
        result = work / "preview"
        result.mkdir()
        target_assets = result / "TrainzResources"
        target = target_assets / relative
        files = dict(prior["members"])
        for name, expected in files.items():
            link(assets / name, target_assets / name, expected)
        for file in sorted((stock / SUPPLEMENT).rglob("*")):
            if file.is_file():
                rel = file.relative_to(stock).as_posix()
                if rel not in files:
                    expected = digest(file)
                    link(file, target_assets / rel, expected)
                    files[rel] = expected
        plan_path = result / "stock-actor-plan.json"
        compact(plan_path, plan)
        observed = probe(dll, target_assets, result, plan_path, "stock-actor-mounts")
        display = {row["actor"]: row for row in observed["positions"]}
        scripts[RAIL_END] = json.loads(observed["railEndScript"])
        raw_placements = (source / "scenery.bin").read_bytes()
        old_parts, names = read_tlsp(raw_placements)
        parts = [(row[0], row[1:4], row[4], row[6]) for row in old_parts]
        if any(row[5] != 1.0 for row in old_parts):
            raise ValueError("Existing placement scale changed")
        changed_mesh_words = set()
        turntables = []
        for actor, model in prior["turntableModelOwners"].items():
            wire, indices = model["sourceKuid"], model["placements"]
            key = wire.rsplit(":", 1)[0]
            original_models = assembly["assets"][key]["meshes"]
            remapped = observed["tableMeshes"][wire]
            for index, original, selected in zip(indices, original_models, remapped, strict=True):
                mesh_id, position, yaw, name = parts[index]
                if (mesh_id, original["file"], original["spinner"]) != (
                        original["meshId"], selected["file"], selected["spinner"]):
                    raise ValueError("Signal supplement changed a turntable model contract")
                parts[index] = (selected["meshId"], position, yaw, name)
                changed_mesh_words.add(index)
            assembly["assets"][key]["meshes"] = remapped
            turntables.append(dict(actor=int(actor), wire=wire, kuid=key, deck=model["deck"]))

        def place(actor, meshes, name, position, yaw):
            if name not in names:
                names.append(name)
            owner = missing[actor]["placementIndices"]
            for mesh in meshes:
                owner.append(len(parts))
                parts.append((mesh, position, yaw, names.index(name)))
            return owner

        for house in plan["houses"]:
            place(house["actor"], [142, 141], stock_house["name"], house["position"], house["yaw"])
        drawn_offsets = set()
        admitted = Counter()
        final_mounts = []
        for mount in plan["mounts"]:
            actor, key = mount["actor"], mount["kuid"]
            if actor not in display:
                continue
            pose = display[actor]
            meta = scripts[key]
            name = meta["asset"]["username"]
            meshes = [observed["railEndMesh"]] if key == RAIL_END else mount["meshes"]
            positions = place(actor, meshes, name, pose["position"], pose["yaw"])
            offset = missing[actor]["recordOffset"]
            drawn_offsets.add(offset)
            source_mounts[offset].update(assetName=name, trackside=mount["offset"], placementIndices=positions,
                                         resolvedPosition=pose["position"], yaw=pose["yaw"], center=pose["centre"],
                                         positionSource="saved-track-coordinate-and-asset-offset")
            registry["objects"].append({**meta, "id": f"native:route:{actor}", "native_source_member": "route/mapfile.obs",
                                        "native_source_id": actor, "world_pos": pose["position"], "yaw": pose["yaw"],
                                        "host": dict(source_handle=mount["handle"], source_distance=mount["distance"],
                                                     facing=1 if mount["forward"] else -1)})
            admitted[key] += 1
            final_mounts.append({**mount, **pose})
        attachments["unresolved"] = [row for row in attachments["unresolved"] if row["recordOffset"] not in drawn_offsets]
        attachments["placedPieces"] += sum(len(missing[actor]["placementIndices"]) for actor in display)
        final_plan = result / "stock-actor-verified-plan.json"
        compact(final_plan, {"mounts": final_mounts, "houses": plan["houses"], "tables": turntables})
        write_tlsp(work / "scenery.bin", parts, names)
        changed = (work / "scenery.bin").read_bytes()
        for index in range(len(old_parts)):
            start = 12 + index * 28
            end = start + 28
            if index in changed_mesh_words:
                start += 4
            if changed[start:end] != raw_placements[start:end]:
                raise ValueError("Appending stock actors changed established placement geometry")
        (work / "scenery.bin").replace(target / "scenery.bin")
        for name, data in zip(CHANGES[1:], (assembly, scenery, attachments, registry), strict=True):
            pending = work / name
            compact(pending, data)
            pending.replace(target / name)
        actual = probe(dll, target_assets, result, final_plan, "stock-actors-compiled", verify=True)
        for name in CHANGES:
            files[(relative / name).as_posix()] = digest(target / name)
        proof = dict(prior)
        proof["drawableActorCounts"]["JBOm"] += len(plan["houses"])
        proof["drawableActorCounts"]["bOgs"] += len(final_mounts)
        for key, count in list(admitted.items()) + [(HOUSE, len(plan["houses"]))]:
            group = key + (":127/JBOm" if key == HOUSE else ":127/bOgs")
            proof["omittedByExactKuidAndClass"][group] -= count
            if not proof["omittedByExactKuidAndClass"][group]:
                proof["omittedByExactKuidAndClass"].pop(group)
        write(result / "receipt.json", {**proof, "members": files, "parts": len(parts),
              "addedExactStockActors": {**admitted, HOUSE: len(plan["houses"])},
              "tracksideRegistry": prior["tracksideRegistry"] + len(final_mounts),
              "compiledStockActorProof": actual, "stockActorRefusals": observed["rawRefusals"]})
        result.rename(output)
    print(f"Admitted {len(final_mounts)} exact signals and {len(plan['houses'])} stock houses.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for argument in ("preview", "dll", "output"):
        parser.add_argument(argument, type=Path)
    args = parser.parse_args()
    stage(args.preview.absolute(), args.dll.resolve(), args.output.absolute())
