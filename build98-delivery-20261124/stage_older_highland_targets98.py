"""Stage the original older Highland map targets through the stock window reader."""

import argparse
from collections import Counter
import math
from pathlib import Path
import struct
from tempfile import TemporaryDirectory

from prepare_older_highland_scenery_r62498 import compact
from stage_highland_scene_preparation98 import digest, link, read, write
from stage_older_highland_classification98 import original_sources
from stage_older_highland_navigation98 import FILE as NAVIGATION, KUID, MAP, OBS_SHA, TRACK_SHA
from stage_older_highland_speedboards98 import CLASSIC


RANGES = "backend/track-trigger-ranges83.json"
REGISTRY = f"maps/{MAP}/trackside_scripts.json"
INPUTS = ("source_attachments.json", "trackside_scripts.json", "authored_route.trk")
YARD_SIGN = "-1:100854"


def word(value):
    return struct.unpack("<I", struct.pack("<f", value))[0]


def prepare(assets, prior, classic):
    directory = assets / "maps" / MAP
    obs = directory / "native-source/route/mapfile.obs"
    if digest(obs) != OBS_SHA or digest(directory / INPUTS[2]) != TRACK_SHA:
        raise ValueError("The original older Highland OBS9 or TRK differs")
    raw = obs.read_bytes()
    navigation = read(assets / NAVIGATION)
    nav = navigation["maps"][MAP]
    ledger = nav["ledger"]
    if any(digest(directory / name) != expected for name, expected in ledger.items()):
        raise ValueError("The base Trackside ledger differs from its exact route policy")
    registry = read(assets / REGISTRY)
    old_rows = {row["id"]: row for row in registry["objects"]}
    attachments = {row["recordOffset"]: row for row in read(directory / INPUTS[0])["instances"]}
    names = {row["recordId"]: row for row in read(directory / "source_scenery.json")["records"]}
    classic_sources = original_sources(classic, {"-1:6131", "-1:6132", YARD_SIGN})
    for key, source in classic_sources.items():
        if source["configSha256"] != navigation["assets"][key + ":127"]["configSha256"]:
            raise ValueError(f"Classic target config differs from the verified navigation input: {key}")
    windows, yard = [], []
    for row in nav["instances"]:
        role = row["role"]
        if role == "speedboard":
            continue
        actor, offset, coordinate = (row[k] for k in ("actor", "recordOffset", "rawCoordinateOffset"))
        source = attachments[offset]
        handle, distance_word, forward = row["handle"], row["distanceBits"], row["forward"]
        if (names[actor]["recordOffset"] != offset or raw[offset:offset + 4] != b"2Ost" or
                struct.unpack_from("<I", raw, offset - 4)[0] != actor or
                struct.unpack_from("<4I", raw, coordinate) != (0, handle, distance_word, forward) or
                (source["resolvedHandle"], word(source["resolvedDistance"]), source["resolvedForward"]) !=
                (handle, distance_word, forward) or source["name"] != row["name"] or
                source["sourceKuid"] != row["wireKuid"]):
            raise ValueError(f"Map target differs from its original actor or coordinate: {actor}")
        key, kuid, ranges = row["key"], source["kuid"], row["primaryWindowWords"]
        facing = 1 if forward else -1
        if role == "decoration" and kuid == YARD_SIGN and ranges is None:
            if key in old_rows or names[actor]["placementIndices"] or raw[coordinate - 1] != 0:
                raise ValueError(f"Unexpected live owner for the held yard sign {actor}")
            yard.append(dict(actor=actor, key=key, kuid=kuid, recordOffset=offset, name=row["name"],
                             handle=handle, distanceBits=distance_word, forward=forward,
                             sourcePoseWords=row["sourcePoseWords"], sourceAttachment=source,
                             nativeRole=role, renderStatus="no verified compiled placement"))
            continue
        if (role not in ("trackmark", "trigger") or ranges is None or raw[coordinate - 9] != 1 or
                list(struct.unpack_from("<2I", raw, coordinate - 8)) != ranges or
                not all(math.isfinite(x) and x >= 0 for x in struct.unpack_from("<2f", raw, coordinate - 8))):
            raise ValueError(f"Map event owner has no valid original primary window: {actor}")
        host = dict(source_handle=handle, source_distance=source["resolvedDistance"], facing=facing)
        if role == "trigger":
            cfg = classic_sources[kuid]
            if key in old_rows or cfg["scriptClass"] != "Trigger" or source["assetName"] != cfg["name"]:
                raise ValueError(f"Trigger duplicates an existing owner or differs from its Classic config: {actor}")
            registry["objects"].append(dict(id=key, kind=role, **{"class": cfg["scriptClass"]},
                asset=dict(kuid=kuid, username=cfg["name"], asset_kind=cfg["kind"]),
                native_source_member="route/mapfile.obs", native_source_id=actor,
                world_pos=source["resolvedPosition"], yaw=source["yaw"], host=host))
        elif old_rows[key]["kind"] != role or old_rows[key]["asset"]["kuid"] != kuid or old_rows[key]["host"] != host:
            raise ValueError(f"Existing trackmark differs from its original event owner: {actor}")
        windows.append(dict(routeId=key, kuid=kuid, recordOffset=offset, sourceHandle=handle,
                            sourceDistanceBits=distance_word, facing=facing, rangeWords=ranges))
    if Counter(row["kuid"] for row in windows) != {"-1:6132": 18, "-1:6131": 2} or len(yard) != 2:
        raise ValueError("Unexpected original older Highland map target population")
    catalogue = read(assets / RANGES)
    if catalogue["schema"] != "original-map-track-trigger-ranges/1" or MAP in catalogue["maps"]:
        raise ValueError("Expected the original stock trigger range catalogue")
    return registry, windows, yard, navigation, catalogue, classic_sources


def stage(preview, classic, output):
    if output.exists():
        raise FileExistsError("Choose a fresh private map-target fixture")
    prior = read(preview / "receipt.json")
    if prior["mapKuid"] != KUID or prior["privateOnly"] is not True or "classificationSource" not in prior:
        raise ValueError("Expected the classified older Highland private runtime fixture")
    assets = preview / "TrainzResources"
    registry, windows, yard, navigation, catalogue, classic_sources = prepare(assets, prior, classic)
    changes = (REGISTRY, RANGES, NAVIGATION)
    with TemporaryDirectory(dir=output.parent, prefix=".older-highland-targets-") as scratch:
        result = Path(scratch) / "preview"
        target = result / "TrainzResources"
        files = dict(prior["members"])
        for name, expected in files.items():
            if name not in changes:
                link(assets / name, target / name, expected)
            elif digest(assets / name) != expected:
                raise ValueError(f"Inherited runtime member differs: {name}")
        compact(target / REGISTRY, registry)
        files[REGISTRY] = digest(target / REGISTRY)
        navigation["maps"][MAP]["ledger"]["trackside_scripts.json"] = files[REGISTRY]
        compact(target / NAVIGATION, navigation)
        files[NAVIGATION] = digest(target / NAVIGATION)
        directory = target / "maps" / MAP
        catalogue["maps"][MAP] = dict(inputs={name: digest(directory / name) for name in INPUTS},
                                       rows=windows, unadmitted=[])
        compact(target / RANGES, catalogue)
        files[RANGES] = digest(target / RANGES)
        proof = dict(members={name: files[name] for name in changes}, triggerRows=18,
                     existingTrackmarks=2, yardSigns=len(yard))
        write(result / "map-target-source-proof.json", dict(windows=windows, yardSigns=yard, classic=classic_sources))
        write(result / "receipt.json", {**prior, "members": files, "mapTargetSource": proof,
              "navigationSource": {**prior["navigationSource"], "sha256": files[NAVIGATION]}})
        result.rename(output)
    print(f"Staged 18 triggers and 20 primary windows. Navigation policy {files[NAVIGATION]}.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("preview", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--classic", type=Path, default=CLASSIC)
    args = parser.parse_args()
    stage(args.preview.absolute(), args.classic.absolute(), args.output.absolute())
