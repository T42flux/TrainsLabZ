"""Install exact Classic crossing and turntable metadata into the private Highland scene."""

import argparse
from collections import Counter
from pathlib import Path
import struct
from tempfile import TemporaryDirectory

from normalize_local_route_obs98 import packed_kuid
from normalize_local_route_track98 import validate_trk
from prepare_legacy_highland_ground_r62298 import KUID, MAP, TRACK_SHA
from prepare_older_highland_scenery_r62498 import OBS_SHA, actor_rows
from stage_external_native_map_terrain98 import install as install_map_tiles
from stage_highland_scene_preparation98 import digest, link, read, write
from native_attachments import records
from source_semantics62 import decode_special


def source_tables(map_directory):
    track_file = map_directory / "authored_route.trk"
    obs_file = map_directory / "native-source/route/mapfile.obs"
    if digest(track_file) != TRACK_SHA or digest(obs_file) != OBS_SHA:
        raise ValueError("The original Classic Highland TRK or OBS bank changed")
    raw_track, raw_obs = track_file.read_bytes(), obs_file.read_bytes()
    _, frames = validate_trk(raw_track)
    links = {}
    owner_records = {}
    for kind, offset, handle in frames:
        if kind != "tSkt":
            continue
        a, b = struct.unpack_from("<2I", raw_track, offset + 20)
        links[handle] = {"knotA": a, "knotB": b}
    census = Counter(row["tag"] for row in actor_rows(raw_obs))
    if census["rCbo"] or census["bOtt"] != 2 or sum(census.values()) != 20309:
        raise ValueError("Unexpected crossing or turntable count in the exact source OBS9")
    for offset, tag, end in records(raw_obs):
        if tag != b"bOtt":
            continue
        identity, = struct.unpack_from("<I", raw_obs, offset - 4)
        key = packed_kuid(*struct.unpack_from("<II", raw_obs, offset + 4))
        model = decode_special(raw_obs, offset, tag, end, links)
        owner_records[identity] = {**model, "offset": offset, "recordId": identity, "tag": "bOtt",
                                   "kuid": key.rsplit(":", 1)[0], "sourceKuid": key}

    retained = read(map_directory / "source_scenery.json")["records"]
    tables = {row["recordId"]: row for row in retained if row["tag"] == "bOtt"}
    if tables.keys() != owner_records.keys() or tables.keys() != {710, 2194}:
        raise ValueError("The exact turntable record identities differ")
    claimed = set()
    for identity, owner in owner_records.items():
        row = tables[identity]
        if row["recordOffset"] != owner["offset"] or row["sourceKuid"] != owner["sourceKuid"] or row["placementIndices"]:
            raise ValueError(f"Turntable owner {identity} does not match the original undrawn scene record")
        uses = Counter()
        for outlet in owner["outlets"]:
            handle = outlet["handle"]
            if handle in claimed:
                raise ValueError(f"Turntable outlet {handle} has duplicate ownership")
            claimed.add(handle)
            uses.update(outlet["knots"])
        if len(dict(owner["knotStates"])) != len(owner["knotStates"]) or dict(owner["knotStates"]) != uses:
            raise ValueError(f"Turntable owner {identity} has different knot-use counts")
    return census, list(owner_records.values())


def stage(preview, output, map_tiles=None):
    if output.exists():
        raise FileExistsError("Choose a fresh private compound preview")
    prior = read(preview / "receipt.json")
    if prior["privateOnly"] is not True or prior["mapKuid"] != KUID or prior["route"] != MAP:
        raise ValueError("Expected the exact private older Highland scene")
    assets = preview / "TrainzResources"
    relative = Path("maps") / MAP
    census, tables = source_tables(assets / relative)
    with TemporaryDirectory(dir=output.parent, prefix=".older-highland-compounds-") as scratch:
        result = Path(scratch) / "preview"
        target = result / "TrainzResources"
        files = dict(prior["members"])
        for name, expected in files.items():
            link(assets / name, target / name, expected)
        map_directory = target / relative
        write(map_directory / "crossing_data.json", {
            "schema": "trainzlab-crossing-data/1", "routeKuid": KUID, "sourceObsSha256": OBS_SHA,
            "originalActorCount": sum(census.values()), "crossingSources": census["rCbo"],
            "assets": {}, "instances": [],
        })
        write(map_directory / "special_records.json", tables)
        for name in ("crossing_data.json", "special_records.json"):
            files[(relative / name).as_posix()] = digest(map_directory / name)
        if map_tiles is not None:
            map_receipt = install_map_tiles(map_tiles, map_directory)
            files[(relative / "native_map_terrain.json").as_posix()] = map_receipt["manifestSha256"]
            files.update({(relative / name).as_posix(): pin for name, pin in map_receipt["members"].items()})
            write(result / "map-tiles-receipt.json", map_receipt)
        write(result / "receipt.json", {
            **prior, "members": files, "nativeCrossings": census["rCbo"],
            "nativeTurntableOwners": {str(row["recordId"]): [link["handle"] for link in row["outlets"]]
                                      for row in tables},
            "turntableShapeOwnersPending": [row["sourceKuid"] for row in tables],
        })
        result.rename(output)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("preview", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--map-tiles", type=Path)
    options = parser.parse_args()
    stage(options.preview.absolute(), options.output.absolute(), options.map_tiles)
