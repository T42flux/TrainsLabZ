"""Stage and verify a private map-only Northbay editor over the exact r584 scene."""

import argparse
from collections import Counter
import os
from pathlib import Path

from import_local_kuid98 import config_key, label, parse_chump
from stage_highland_scene_preparation98 import digest, link, read, write
from stage_inherited_candidate98 import walk_stage
from verify_usa_fresh_junction_block98 import decode_rows


HERE = Path(__file__).resolve().parent
BASE_NAME = "r584-private-route-pair"
BASE_SHA = "5cb788bb6847384199ec2a01fae9d79582a427fde119cbfaff745d3ea8018eeb"
MAP_ID = "northbay-county-ts10"
KUID = "44700:829045:1"
IDENTITY = "970000:829045"
RUNTIME_ID = "route-editor-northbay-county-ts10"
MAP = Path("maps") / MAP_ID
EDITOR = MAP / "surveyor"
BUNDLE = EDITOR / "bundles" / RUNTIME_ID
EVIDENCE = EDITOR / "evidence"
DESCRIPTOR = EDITOR / "route-only.json"
MAPPING = EDITOR / "source_scenery.json"
RESOURCE_ROOT = EDITOR / "resources"
SEEDS_NAME = "northbay-fresh-editor-profile-inputs-r3"
SEEDS_SHA = "5807f5b19e72844a79d2e1a8a2dbec69e0c38193f4507260c92f27e66e40fffb"
ROUTE_NAME = "r553-northbay-editor-scene-r2"
ROUTE_SHA = "cbd63f2aa69eba6879df07243830a50c71bb8cabf4b672cad0a80d3abec8cdf3"
VISUAL_NAME = "northbay-editor-visual-ownership-r2"
VISUAL_SHA = "1945c1319bb1a680d7ea28a2afca199124f0c3c75102b30b5b965ea399e7839b"
POINT_MEMBER = Path("evidence/profile-dat-point-block.bin")
ROUTE_MEMBERS = (
    "route/config.chump", "route/mapfile.bmk", "route/mapfile.gnd", "route/mapfile.lyr",
    "route/mapfile.obs", "route/mapfile.trc", "route/mapfile.trk",
)
SESSION_MEMBERS = (
    "session/config.chump", "session/profile.lyr", "session/profile.obs",
    "session/profile.rlr", "session/profile.trk",
)
SCENE = {
    Path("manifest.json"): "911d1b8cc0aac9149021e1ef302074e2b87b95b5ec70d1a3ef899506851f0b09",
    MAP / "manifest.json": "33c99325356da7bfad269f7d78c8d99d8a74ad8bede1ea3da8d582d7d68f577c",
    MAP / "scenery_assembly.json": "41a4b3a58650ceda847fdfd54dfec770c1ab408abd192d3b7224147a624d64a9",
    MAP / "source_scenery.json": "754c3db3b134aaf439f31937ba76f3ab0a440805e4b64b541069aa311c04ccbc",
    MAP / "native-source/route/mapfile.obs": "4d5aa9dd2606abc394391ba6cb852644ec02beceab4ea76349037fa00b38f7eb",
    MAP / "native-source/route/mapfile.gnd": "557dcfd4e957fd5f9bffeb43f5762f5dda9457df9fbce670ba1826d4bfc0029a",
    MAP / "authored_route.trk": "627a1e2a12f018e6dd2662f384cfb4731426e56cdec805ba357f1e9f3e55b7c5",
    MAP / "external-northbay-physical-trackside/receipt.json": "42563117d3ec9416681c349f36a2ba51af8e09049ea929cf0b28a2be1db3a315",
    MAP / "external-northbay-night-scenery/receipt.json": "9fe283e2871c18d460b969ae9ae31cacce2f0b6b32144179145aab8a7d8cc245",
    MAP / "northbay-water-filling/receipt.json": "83016db15a9b29c89aed74400f2a3770dc4844b6af63f7523ed3211a6fc9a1da",
    MAP / "northbay-industry-source.json": "6a4d85151c4a96aa029f3ea82aa3c04951b217faaac7b9e6317ee3c4457ecb24",
}


def require(condition, message):
    if not condition:
        raise ValueError(message)


def checked(path, expected):
    require(path.is_file() and digest(path) == expected, f"Changed pinned source: {path}")
    return read(path)


def inputs(base):
    require(base.name == "TrainzResources" and base.parent.name == BASE_NAME,
            "Use the exact r584 private route pair's TrainzResources")
    checked(base.parent / "receipt.json", BASE_SHA)
    require(not (base / EDITOR).exists(), "The inherited Northbay stage already has an editor owner")
    for relative, sha in SCENE.items():
        require(digest(base / relative) == sha, f"Changed scene input {relative}")
    manifest = read(base / MAP / "manifest.json")
    require(manifest["id"] == MAP_ID and manifest["routePreparationOnly98"] is True
            and manifest["sourceRoute"] == {"kuid": KUID, "config": "native-source/route"},
            "Unexpected Northbay scene identity")
    route_root, visual_root, seed_root = (HERE / name for name in (ROUTE_NAME, VISUAL_NAME, SEEDS_NAME))
    route = checked(route_root / "receipt.json", ROUTE_SHA)
    visual = checked(visual_root / "receipt.json", VISUAL_SHA)
    seeds = checked(seed_root / "receipt.json", SEEDS_SHA)
    route_hashes = {name: route["members"][name] for name in ROUTE_MEMBERS}
    require(route["routeKuid"] == visual["routeKuid"] == seeds["routeKuid"] == KUID
            and visual["baseEditorReceiptSha256"] == ROUTE_SHA and visual["baseRouteMembers"] == route_hashes
            and route_hashes["route/mapfile.obs"] == seeds["editorObsSha256"]
            and route_hashes["route/mapfile.trk"] == seeds["editorTrkSha256"] == SCENE[MAP / "authored_route.trk"]
            and route_hashes["route/mapfile.gnd"] == SCENE[MAP / "native-source/route/mapfile.gnd"]
            and visual["originalObsSha256"] == SCENE[MAP / "native-source/route/mapfile.obs"]
            and visual["originalPlacementMapSha256"] == SCENE[MAP / "source_scenery.json"]
            and visual["nightSourceReceiptSha256"] == SCENE[MAP / "external-northbay-night-scenery/receipt.json"]
            and visual["waterSourceReceiptSha256"] == SCENE[MAP / "northbay-water-filling/receipt.json"],
            "The route banks, visual ownership and actual scene differ")
    require(seeds["originalProfileKuid"] is None and seeds["completeDat"] is False
            and seeds["profileKuid"] == IDENTITY
            and set(name for name in seeds["outputs"] if name.startswith("session/")) == set(SESSION_MEMBERS)
            and not (seed_root / "session/profile.dat").exists(), "The working seeds are not the pinned draft cohort")
    plan = {BUNDLE / name: (route_root / name, sha) for name, sha in route_hashes.items()}
    plan.update((BUNDLE / name, (seed_root / name, seeds["outputs"][name]["sha256"])) for name in SESSION_MEMBERS)
    for name in sorted(seeds["outputs"]):
        relative = Path(name)
        if relative.parts[0] == "evidence":
            plan[EDITOR / relative] = seed_root / relative, seeds["outputs"][name]["sha256"]
    plan[EVIDENCE / "fresh-seeds-r3.json"] = seed_root / "receipt.json", SEEDS_SHA
    plan[MAPPING] = visual_root / "source_scenery.json", visual["members"]["source_scenery.json"]
    for path, (source, sha) in plan.items():
        require(path.is_relative_to(EDITOR) and path.name != "profile.dat" and digest(source) == sha,
                f"Changed or unsupported prepared input {path}")
    return plan, route_hashes, visual, seeds


def verify(target, expected_pins, visual, seeds):
    descriptor = read(target / DESCRIPTOR)
    pins = {Path(item["path"]): item["sha256"] for item in descriptor["files"]}
    require(len(pins) == len(descriptor["files"]) and pins == expected_pins
            and all(digest(target / relative) == sha for relative, sha in pins.items()),
            "Stage readback disagrees with original descriptor pin inventory")
    require(descriptor["routeOnly98"] is True and descriptor["profiles"] == [{
        "bundle": BUNDLE.as_posix(), "profileSha256": SEEDS_SHA, "runtimeSessionId": RUNTIME_ID,
        "sourceIdentity": IDENTITY,
    }], "The route editor descriptor has a different working identity")
    session = target / BUNDLE / "session"
    require({item.name for item in session.iterdir()} == {Path(name).name for name in SESSION_MEMBERS}
            and not any((target / EDITOR).rglob("profile.dat")), "An unexpected session member was published")
    draft = parse_chump((session / "config.chump").read_bytes())
    require(label(config_key(draft["kuid"])) == IDENTITY + ":0" and draft["kind"] == "profile"
            and label(config_key(draft["map-kuid"])) == KUID and label(config_key(draft["kuid-table"]["0"])) == KUID,
            "The working config does not admit the exact Northbay route")
    overlay = read(target / MAPPING)
    records = overlay["records"]
    occurrences = [number for record in records for number in record["placementIndices"]]
    require(overlay["sourceObsSha256"] == seeds["editorObsSha256"] and len(records) == visual["actors"] == 22326
            and len({record["recordId"] for record in records}) == len(records)
            and sorted(occurrences) == list(range(visual["liveMeshOccurrences"])) and len(occurrences) == 28971,
            "The visual ownership no longer covers the inherited scene")
    points = decode_rows((target / EDITOR / POINT_MEMBER).read_bytes())
    require(set(points) == {record["recordId"] for record in records if record["tag"] == "bOnj"}
            and len(points) == seeds["initialPointState"]["owners"] == 109
            and {str(branch): count for branch, count in Counter(points.values()).items()} ==
            seeds["initialPointState"]["directions"], "The initial point bank no longer covers exact actor owners")
    return {
        "actors": len(records), "scenePlacements": len(occurrences), "initialPoints": len(points),
        "pointDirections": seeds["initialPointState"]["directions"],
        "routeMembers": len(ROUTE_MEMBERS), "workingSessionMembers": len(SESSION_MEMBERS),
        "verifiedPins": len(pins), "nativeProfileDatPresent": False,
    }


def stage(base, destination):
    require(not destination.exists() and destination.parent.resolve() == base.parent.parent.resolve(),
            "Use a fresh sibling of the r584 private route pair")
    plan, route_hashes, visual, seeds = inputs(base)
    target = destination / "TrainzResources"
    target.mkdir(parents=True)
    inherited = 0
    for source, relative, _, files in walk_stage(base):
        parent = target / relative
        parent.mkdir(exist_ok=True)
        for name in files:
            os.link(source / name, parent / name)
            inherited += 1

    for relative, (source, sha) in plan.items():
        link(source, target / relative, sha)
    resources = target / RESOURCE_ROOT
    resources.mkdir()
    source_index = RESOURCE_ROOT / "index.json"
    write(target / source_index, {
        "schema": "trainzlab-northbay-route-editor-resources/1", "routeKuid": KUID,
        "source": BASE_NAME, "liveSceneAssemblySha256": SCENE[MAP / "scenery_assembly.json"],
        "sourceObsSha256": visual["originalObsSha256"], "visualOwnershipReceiptSha256": VISUAL_SHA,
        "looseSourceAssetMembers": 0,
    })
    pins = SCENE | {relative: entry[1] for relative, entry in plan.items()} | {source_index: digest(target / source_index)}
    descriptor = {
        "schema": "trainslabz-surveyor-content/1", "mapId": MAP_ID, "user": -2,
        "routeOnly98": True, "routeOnlyEvidence98": (EVIDENCE / "fresh-seeds-r3.json").as_posix(),
        "routeOnlyPoints98": (EDITOR / POINT_MEMBER).as_posix(),
        "profiles": [{
            "bundle": BUNDLE.as_posix(), "profileSha256": SEEDS_SHA,
            "runtimeSessionId": RUNTIME_ID, "sourceIdentity": IDENTITY,
        }],
        "sceneObs": (BUNDLE / "route/mapfile.obs").as_posix(),
        "sceneGround": (BUNDLE / "route/mapfile.gnd").as_posix(),
        "sceneTrack": (BUNDLE / "route/mapfile.trk").as_posix(),
        "mapping": MAPPING.as_posix(), "assembly": (MAP / "scenery_assembly.json").as_posix(),
        "resources": RESOURCE_ROOT.as_posix(),
        "files": [{"path": path.as_posix(), "sha256": pins[path]} for path in sorted(pins, key=Path.as_posix)],
    }
    write(target / DESCRIPTOR, descriptor)
    status = verify(target, pins, visual, seeds)
    require(all((base / path).samefile(target / path) for path in SCENE), "The inherited scene files were not hardlinked")
    receipt = {
        "schema": "trainzlab-northbay-route-editor-fixture/1", "routeKuid": KUID, "privateLocalUse": True,
        "inheritedScene": BASE_NAME, "inheritedFixtureReceiptSha256": BASE_SHA, "inheritedHardlinks": inherited,
        "routePreparationReceiptSha256": ROUTE_SHA, "visualOwnershipReceiptSha256": VISUAL_SHA,
        "freshSeedsReceiptSha256": SEEDS_SHA, "descriptor": DESCRIPTOR.as_posix(),
        "descriptorSha256": digest(target / DESCRIPTOR), "sourceRouteMembers": route_hashes, "readback": status,
        "scope": "Map-only staging and data readback. Scene admission and editor operations require the guarded port entry.",
    }
    write(destination / "receipt.json", receipt)
    return receipt


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("base", type=Path)
    parser.add_argument("destination", type=Path)
    arguments = parser.parse_args()
    print(stage(arguments.base, arguments.destination)["readback"])
