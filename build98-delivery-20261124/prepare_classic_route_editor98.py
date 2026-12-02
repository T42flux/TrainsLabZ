"""Prepare a map-only editor bundle from an exact installed Classic OBS9 route."""

import argparse
from hashlib import sha256
import json
import os
from pathlib import Path
import re
import struct

from import_local_kuid98 import config_key, label, parse_chump
from prepare_fresh_session_bundles98 import draft_config, original_wire_inputs
from stage_inherited_candidate98 import walk_stage
from stage_prepared_classic_playtest98 import member as scene_member


ROUTE_MEMBERS = ("config.chump", "mapfile.bmk", "mapfile.gnd", "mapfile.lyr", "mapfile.obs",
                 "mapfile.rlr", "mapfile.trc", "mapfile.trk")
EMPTY_LAYERS = "defafa86a3adeab72152c1737100e9671cc21248ad1d74c44686e6c80d42aeaa"
EMPTY_TEMPLATE = {
    "config.chump": "ce4065d8e92ca3dabdb5661c816e3160aa49323423ce290409b241c2910fd71a",
    "profile.obs": "d8c4daf405ac605bec724afa937820363b3b2c146a6fde6369b470d28a9b53b9",
    "profile.trk": "4c9ae78837116f31db12ac3a15dfdbc195b90ef3365746787c398f443c897d7b",
    "profile.rlr": "676d1128a6d2dbc45b6df4075bf8754ce87d7781afabdfe7b9c6369fb644ee3a",
}
FRAME = struct.Struct("<I4sIiI")
HEADER = struct.pack("<3I", 9, 5, 9)
TRAILER = struct.pack("<6I", 0xffffffff, 16, 0xfeedceeb, 5, 9, 0xffffffff)


def digest(data):
    return sha256(data).hexdigest()


def require(condition, message):
    if not condition:
        raise ValueError(message)


def checked(path, expected):
    data = path.read_bytes()
    require(digest(data) == expected, f"Classic editor input changed: {path}")
    return data


def write_json(path, body):
    with path.open("x", encoding="utf-8", newline="\n") as stream:
        json.dump(body, stream, ensure_ascii=False, separators=(",", ":"))
        stream.write("\n")


def placement_owners(obs, projection):
    require(obs.startswith(HEADER), "Classic editor needs an OBS9 source")
    require(projection["schema"] == "source-scenery/1", "Unknown source scenery projection")
    owners = {row["recordId"]: row for row in projection["records"]}
    require(len(owners) == len(projection["records"]), "Duplicate source scenery ownership")
    output = []
    occurrences = []
    cursor = len(HEADER)
    while obs[cursor:cursor + 4] != TRAILER[:4]:
        identity, tag, content, user, size = FRAME.unpack_from(obs, cursor)
        row = owners.pop(identity)
        end = cursor + FRAME.size + size
        wire_key = f"{user}:{content}"
        require((row["recordOffset"], row["tag"], row["sourceBodySha256"]) ==
                (cursor + 4, tag.decode("ascii"), digest(obs[cursor + FRAME.size:end])),
                f"Source scene projection differs at OBS actor {identity}")
        occurrences.extend(row["placementIndices"])
        output.append({"recordId": identity, "recordOffset": cursor + 4, "tag": row["tag"],
                       "kuid": wire_key, "placementIndices": row["placementIndices"]})
        cursor = end
    require(not owners and obs[cursor:] == TRAILER, "OBS extent or scene actor inventory differs")
    require(sorted(occurrences) == list(range(len(occurrences))), "The scene has missing or duplicate placement owners")
    return {"schema": projection["schema"], "sourceObsSha256": digest(obs), "records": output,
            "extractionSkipped": projection["extractionSkipped"]}, len(occurrences)


def prepare(input_plan, originals, layer_template, destination):
    input_plan = input_plan.resolve()
    plan = json.loads(input_plan.read_bytes())
    assets = (input_plan.parent / plan["assets"]).resolve()
    require(plan["schema"] == "trainzlab-classic-playtest-input/1" and
            not destination.resolve().is_relative_to(assets), "Use a verified input and a fresh output outside its asset tree")
    map_id, route_kuid = plan["map"], plan["kuid"]
    require(re.fullmatch(r"[a-z0-9][a-z0-9-]*", map_id), "Invalid Classic map identifier")
    route = Path("maps") / map_id
    base = assets / route
    scene = json.loads(checked(base / "manifest.json", plan["mapSha256"]))
    require(scene["id"] == map_id and scene["routePreparationOnly98"] is True and
            scene["sourceRoute"] == {"kuid": route_kuid, "config": "native-source/route"},
            "The scene does not declare the exact source map")
    declaration = json.loads(checked(base / "route-catalogues.json", plan["cataloguesSha256"]))
    require(declaration["map"] == map_id and not declaration["pending"], "Classic route catalogue preparation is incomplete")
    source_pins = json.loads(originals.read_bytes())
    require(source_pins["mapKuid"] == route_kuid, "Native members belong to a different route")
    native = base / "native-source/route"
    route_data = {name: checked(native / name, source_pins["members"][name]["sha256"]) for name in ROUTE_MEMBERS}
    original_cfg = parse_chump(route_data["config.chump"])
    require(original_cfg["kind"] == "map" and label(config_key(original_cfg["kuid"])) == route_kuid,
            "The original config does not match the registered map")
    shared = {Path(item): sha for item, sha in declaration["playtestSources"].items()
              if not Path(item).is_relative_to(route)}
    for item, sha in declaration["playtestSources"].items():
        checked(scene_member(assets, item), sha)
    track = (base / "authored_route.trk").read_bytes()
    require(track == route_data["mapfile.trk"], "The runtime track differs from the retained Classic TRK")
    projection = json.loads((base / "source_scenery.json").read_bytes())
    mapping, occurrences = placement_owners(route_data["mapfile.obs"], projection)

    wire = original_wire_inputs()
    require(all(digest(wire[name]) == sha for name, sha in EMPTY_TEMPLATE.items()), "Working bank original writer input changed")
    layer = checked(layer_template, EMPTY_LAYERS)
    content = int(route_kuid.split(":")[1])
    identity = f"970000:{content}"
    working = {"config.chump": draft_config(wire["config.chump"], content, route_kuid), "profile.lyr": layer,
               **{name: wire[name] for name in ("profile.obs", "profile.trk", "profile.rlr")}}
    cfg = parse_chump(working["config.chump"])
    require((cfg["kind"], label(config_key(cfg["kuid"])), label(config_key(cfg["map-kuid"])),
             label(config_key(cfg["kuid-table"]["0"]))) == ("profile", identity + ":0", route_kuid, route_kuid),
            "Working config failed exact map identity readback")

    destination.mkdir()
    target = destination / "TrainzResources"
    target.mkdir()
    os.link(assets / "manifest.json", target / "manifest.json")
    for parent, relative, _, files in walk_stage(base):
        output = target / route / relative
        output.mkdir(parents=True, exist_ok=True)
        for name in files:
            os.link(parent / name, output / name)
    for member, expected in {**shared, **{Path(name): sha for name, sha in plan["sidecars"].items()}}.items():
        source = scene_member(assets, member.as_posix())
        checked(source, expected)
        (target / member).parent.mkdir(parents=True, exist_ok=True)
        os.link(source, target / member)

    runtime_id = "route-editor-" + map_id
    editor = route / "surveyor"
    bundle = editor / "bundles" / runtime_id
    (target / bundle / "route").mkdir(parents=True)
    (target / bundle / "session").mkdir()
    for name in ROUTE_MEMBERS:
        os.link(native / name, target / bundle / "route" / name)
    for name, data in working.items():
        (target / bundle / "session" / name).write_bytes(data)
    evidence = editor / "map-only-source.json"
    mapping_path = editor / "source_scenery.json"
    resources = editor / "resources"
    resource_index = resources / "index.json"
    (target / resources).mkdir()
    write_json(target / mapping_path, mapping)
    write_json(target / resource_index, {"schema": "trainzlab-classic-route-editor-resources/1", "routeKuid": route_kuid})
    write_json(target / evidence, {
        "schema": "trainzlab-classic-route-editor-source/1", "mapId": map_id, "routeKuid": route_kuid,
        "routeMembers": {name: digest(data) for name, data in route_data.items()},
        "workingMembers": {name: digest(data) for name, data in working.items()},
        "originalEmptyWriter": EMPTY_TEMPLATE, "sceneProjectionSha256": digest((base / "source_scenery.json").read_bytes()),
    })
    descriptor = editor / "route-only.json"
    descriptor_paths = (Path("manifest.json"), route / "manifest.json", route / "route-catalogues.json",
                        route / "source_scenery.json", route / "scenery_assembly.json", route / "authored_route.trk",
                        *[bundle / "route" / name for name in ROUTE_MEMBERS],
                        *[bundle / "session" / name for name in working], mapping_path, evidence, resource_index)
    to_text = lambda path: path.as_posix()
    write_json(target / descriptor, {
        "schema": "trainslabz-surveyor-content/1", "user": -2, "mapId": map_id, "routeOnly98": True,
        "routeOnlyEvidence98": to_text(evidence),
        "profiles": [{"sourceIdentity": identity, "runtimeSessionId": runtime_id, "bundle": to_text(bundle),
                      "profileSha256": digest((target / evidence).read_bytes())}],
        "sceneObs": to_text(bundle / "route/mapfile.obs"), "sceneGround": to_text(bundle / "route/mapfile.gnd"),
        "sceneTrack": to_text(bundle / "route/mapfile.trk"), "mapping": to_text(mapping_path),
        "assembly": to_text(route / "scenery_assembly.json"), "resources": to_text(resources),
        "files": [{"path": to_text(path), "sha256": digest((target / path).read_bytes())} for path in descriptor_paths],
    })
    staged_plan = dict(plan, assets="TrainzResources", editorDescriptors={**plan.get("editorDescriptors", {}),
        to_text(descriptor): digest((target / descriptor).read_bytes())})
    if "kuidPackages" in plan:
        staged_plan["kuidPackages"] = {str((input_plan.parent / name).resolve(strict=True)): sha
                                       for name, sha in plan["kuidPackages"].items()}
    write_json(destination / "playtest-input.json", staged_plan)
    receipt = {"mapId": map_id, "routeKuid": route_kuid, "actors": len(mapping["records"]), "placements": occurrences,
               "sourceMembersExact": len(ROUTE_MEMBERS), "profileDatWritten": False, "descriptor": to_text(descriptor),
               "descriptorSha256": staged_plan["editorDescriptors"][to_text(descriptor)]}
    write_json(destination / "receipt.json", receipt)
    return receipt


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for argument in ("input_plan", "originals", "layer_template", "destination"):
        parser.add_argument(argument, type=Path)
    args = parser.parse_args()
    print(json.dumps(prepare(args.input_plan, args.originals, args.layer_template, args.destination)))
