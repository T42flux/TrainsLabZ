"""Prepare a guarded state index for the user's original Northbay TS10 first save."""

import argparse
from collections import Counter
from hashlib import sha256
import json
from pathlib import Path
import struct

from import_local_kuid98 import config_key, label, read_config
from normalize_local_route_obs98 import packed_kuid
from prepare_northbay_fresh_editor_profile98 import EDITOR_TRACK, JUNCTIONS, route_points
from probe_northbay_native_track_intake98 import (
    OBS_SHA, OBS_SOURCE, SOURCE, SOURCE_SHA, bank, read_legacy_obs,
)
from probe_northbay_typed_dat_membership98 import pinned, require
from read_northbay_industry_dat_body98 import decode, read_soup
from review_highland_original_export98 import MEMBER, RULE_BANK_TRAILER, driver_setup, read_profile4


ROUTE = "44700:829045:1"
PROFILE = "962128:100007:0"
HERE = Path(__file__).resolve().parent
DAT_SHA = "2398f68c64737a2bd6c0e1884821c8129561126aedf8e9bc18d68e52ef190384"
CONFIG_SHA = "8181454d402134ceefea198dcc4c2182a3746045bdd0ffe95e236ab7e7a81380"
STATE_CLASSES = {"JBOm": 138, "bOnj": 109, "2Ost": 104, "DNIm": 38, "bOgs": 36, "bOtt": 1}
STATE_HEADER = bytes.fromhex("080000000c000000ffffffff")
STATE_TRAILER = bytes.fromhex("ffffffffffffffffffffffff00000000")
STATE_FRAME = struct.Struct("<I4sII")
VERTEX_HEADER = bytes.fromhex("0800000002000000ffffffffffffffff")
VERTEX_TRAILER = bytes.fromhex("ffffffffffffffff00000000")
MAP_VERTEX_HEADER = struct.pack("<II", 8, 2)
MAP_VERTEX_TRAILER = bytes.fromhex("ffffffffffffffffffffffffffffffff00000000")
MAP_VERTEX_INDEX_SHA = "87728de7c993a7079656beb496243b80fe8e5904a1cbc0e1e629fe2789fa624d"
FILE_LIMIT = 1024 * 1024
BACKUP_SIDECARS = {
    "living_railroad.dat": "6c7bb6c3380be53b8d6ed6d33b5728de91a1bcad822c99edb4b3987d21aa5c23",
    "thumbnail.jpg": "bd98f6cbf935e1e793bd9d42023b9aa7ce0fbbf3a4a3fc87de206b09ec61de0b",
}


def digest(data):
    return sha256(data).hexdigest()


def read_partition_index(data):
    version, count = struct.unpack_from("<II", data)
    stop = 8 + count * 5
    require(version == 2 and stop + 8 == len(data), "Unexpected v2 partition index extent")
    rows = list(struct.iter_unpack("<hhB", data[8:stop]))
    require(len({(x, y) for x, y, _ in rows}) == count, "Duplicate profile partition coordinates")
    return rows, data[stop:]


def read_profile_actor_partition(data):
    require(data.startswith(STATE_HEADER) and data.endswith(STATE_TRAILER),
            "Unexpected profile actor partition framing")
    cursor, end = len(STATE_HEADER), len(data) - len(STATE_TRAILER)
    while cursor < end:
        require(cursor + STATE_FRAME.size <= end, "Truncated profile actor record")
        identity, tag, size, reserved = STATE_FRAME.unpack_from(data, cursor)
        first = cursor + STATE_FRAME.size
        stop = first + size
        require(reserved == 0 and 10 <= size and stop <= end, "Unexpected profile actor state frame")
        yield identity, tag, cursor, first, data[first:stop]
        cursor = stop
    require(cursor == end, "Profile actor partition does not reach its exact trailer")


def capture_members(source, receipt, limit=FILE_LIMIT):
    files = {}
    for item in receipt["members"]:
        name, size = item["file"], item["bytes"]
        require(name not in files and Path(name).name == name and 0 <= size <= limit,
                "Invalid original source member")
        path = source / name
        require(path.is_file() and not path.is_symlink() and path.stat().st_size == size,
                f"Original source member differs: {name}")
        files[name] = pinned(path, item["sha256"])
    return files


def first_save_members(source):
    raw = (source / "capture-receipt.json").read_bytes()
    receipt = json.loads(raw)
    require(receipt["routeKuid"] == ROUTE and receipt["profileSha256"] == DAT_SHA
            and receipt["profileVersion"] == 4 and receipt["profileKuid"] == PROFILE,
            "Unexpected source-capture identity")
    files = capture_members(source, receipt)
    auxiliary = source / "auxiliary"
    expected = set(files) | {"capture-receipt.json"}
    sidecars = {}
    if auxiliary.is_dir():
        expected.add(auxiliary.name)
        supplemental = json.loads((auxiliary / "capture-receipt.json").read_bytes())
        require((supplemental["schema"], supplemental["routeKuid"], supplemental["profileKuid"]) ==
                ("trainzlab-user-original-profile-auxiliary-capture/1", ROUTE, PROFILE),
                "Unexpected original auxiliary source identity")
        data = capture_members(auxiliary, supplemental)
        require(set(data) == BACKUP_SIDECARS.keys()
                and set(data) | {"capture-receipt.json"} == {p.name for p in auxiliary.iterdir()},
                "Unexpected original auxiliary member census")
        sidecars = {key: dict(file=f"auxiliary/{key}", bytes=len(value), sha256=digest(value))
                    for key, value in data.items()}
    require(expected == {p.name for p in source.iterdir()},
            "Unexpected files beside the pinned first-save members")
    missing = {name: value for name, value in BACKUP_SIDECARS.items() if name not in files}
    require(len(files) + len(missing) == 235 and all(digest(files[name]) == value
                                                   for name, value in BACKUP_SIDECARS.items() if name in files)
            and all(sidecars[name]["sha256"] == BACKUP_SIDECARS[name] for name in sidecars),
            "Original first-save source census differs")
    config = pinned(source / "config.txt", CONFIG_SHA)
    info = read_config("config.txt", config)
    require((label(config_key(info["kuid"])), label(config_key(info["map-kuid"])), info["kind"]) ==
            (PROFILE, ROUTE, "profile") and info["description"] == "",
            "Exact original profile or route metadata differs")
    return files, digest(raw), info, missing, sidecars


def indexed_files(files):
    result = {}
    for ext, exact_count in (("obs", 40), ("trk", 92), ("vtx", 92), ("rlr", 0)):
        name = f"profile_index.{ext}"
        rows, footer = read_partition_index(files[name])
        expected = [f"profile_{x}_{y}.{ext}" for x, y, _ in rows]
        actual = {name for name in files if name.startswith("profile_")
                  and name.endswith("." + ext) and not name.startswith("profile_index.")}
        require(len(rows) == exact_count and set(expected) == actual and all(flags == 0 for _, _, flags in rows),
                f"Original {ext} partition index differs from its members")
        result[ext] = dict(file=name, entries=expected, footerHex=footer.hex())
    require(all(files[name] == VERTEX_HEADER + VERTEX_TRAILER for name in result["trk"]["entries"]),
            "Unexpected track edits in the first-save profile")
    return result


def actor_index(files, indexes, route_obs):
    route = {row.id: row for row in route_obs}
    joined = {}
    classes = Counter()
    for name in indexes["obs"]["entries"]:
        for identity, tag, row_offset, body_offset, body in read_profile_actor_partition(files[name]):
            require(identity in route and identity not in joined and route[identity].tag == tag,
                    f"Original session actor {identity} does not join the exact TS10 route")
            category = tag.decode("ascii")
            actor = route[identity]
            state_version, game_object_version = struct.unpack_from("<II", body)
            require((state_version, game_object_version) == (102, 1), "Unexpected native actor parent state")
            item = dict(actorId=identity, tag=category, partition=name, recordOffset=row_offset,
                        bodyOffset=body_offset, bodyBytes=len(body), bodySha256=digest(body),
                        routeWireKuid=packed_kuid(actor.content, actor.packed_user), routeBodySha256=digest(actor.body))
            if tag == b"DNIm":
                item["industry"] = decode(body)
            joined[identity] = item
            classes[category] += 1
    require(classes == STATE_CLASSES, "Original first save actor-state coverage differs")
    return [joined[identity] for identity in sorted(joined)], dict(classes)


def vertex_index(files, indexes, knots):
    rows = {}
    for name in indexes["vtx"]["entries"]:
        partition = files[name]
        require(partition.startswith(VERTEX_HEADER) and partition.endswith(VERTEX_TRAILER),
                f"Unexpected vertex partition framing: {name}")
        payload = partition[len(VERTEX_HEADER):-len(VERTEX_TRAILER)]
        for i, (identity, version, kind, flags) in enumerate(struct.iter_unpack("<IIBB", payload)):
            require(identity not in rows and (version, kind) == (2, 7) and flags in (0, 1),
                    "Unexpected profile v2 vertex state")
            rows[identity] = dict(sourceVertexId=identity, partition=name, offset=len(VERTEX_HEADER) + i * 10,
                                  version=version, kind=kind, flags=flags, rawIdInLegacyRoute=identity in knots)
    require(len(rows) == 116 and sum(row["flags"] for row in rows.values()) == 39,
            "Original v2 vertex-state census differs")
    return [rows[identity] for identity in sorted(rows)]


def reconcile_vertex_ids(source, vertices, knots):
    raw = (source / "capture-receipt.json").read_bytes()
    receipt = json.loads(raw)
    require((receipt["schema"], receipt["routeKuid"], receipt["profileKuid"]) ==
            ("trainzlab-user-original-route-bank-capture/1", ROUTE, PROFILE),
            "Unexpected original map vertex source identity")
    files = capture_members(source, receipt, limit=8 * FILE_LIMIT)
    require(len(files) == 234 and set(files) | {"capture-receipt.json"} == {p.name for p in source.iterdir()},
            "Unexpected original map geometry capture census")
    index = files["mapfile_index.vtx"]
    require(digest(index) == MAP_VERTEX_INDEX_SHA and len(index) == 844
            and struct.unpack_from("<II", index) == (2, 92), "Invalid original v2 map vertex index")
    records = {}
    for x, y, flags, _index_word in struct.iter_unpack("<hhBI", index[8:-8]):
        name = f"mapfile_{x}_{y}.vtx"
        frame = files[name]
        require(flags == 4 and frame.startswith(MAP_VERTEX_HEADER) and frame.endswith(MAP_VERTEX_TRAILER),
                "Unexpected map vertex partition framing")
        cursor, stop = len(MAP_VERTEX_HEADER), len(frame) - len(MAP_VERTEX_TRAILER)
        while cursor < stop:
            identity, tag, content, user, size = MEMBER.unpack_from(frame, cursor)
            start = cursor + MEMBER.size
            end = start + size
            require(identity not in records and (tag, content, user) == (b"xVkt", 0xFFFFFFFF, 0xFFFFFFFF)
                    and end <= stop and size in (170, 178), "Invalid original map vertex frame")
            body = frame[start:end]
            require(struct.unpack_from("<I", body)[0] == 7, "Unexpected original map xVkt version")
            records[identity] = (name, cursor, body)
            cursor = end
        require(cursor == stop, "Map vertex partition does not reach its exact trailer")
    require(len(records) == 2391, "Unexpected modern map vertex census")
    legacy_by_pose = {}
    for identity, (tag, _content, _user, body) in knots.items():
        require(tag == b"xVkt" and len(body) == 41 and struct.unpack_from("<I", body)[0] == 3,
                "Unexpected legacy map xVkt version")
        legacy_by_pose.setdefault(body[4:20], []).append(identity)
    for state in vertices:
        name, offset, body = records[state["sourceVertexId"]]
        require(name == state["partition"].replace("profile_", "mapfile_", 1),
                "Original profile vertex does not join its matching map board")
        pose = body[4:20]
        candidates = legacy_by_pose.get(pose, ())
        require(len(candidates) == 1, "Original profile vertex lacks a unique exact legacy pose")
        state.update(mapVertexPartition=name, mapVertexOffset=offset, mapVertexBodySha256=digest(body),
                     legacyKnotId=candidates[0], exactPositionWireHex=pose.hex())
    require(len({state["legacyKnotId"] for state in vertices}) == len(vertices),
            "More than one original profile vertex joined the same legacy point")
    return dict(captureReceiptSha256=digest(raw), indexSha256=MAP_VERTEX_INDEX_SHA,
                mapVertexCount=len(records), verticesJoined=len(vertices),
                vertexPartitions={name: dict(bytes=len(data), sha256=digest(data))
                                  for name, data in sorted(files.items()) if name.endswith(".vtx")})


def junction_state(vertices, route_obs, spans, knots):
    source = HERE / "northbay-junction-source-r526-r3" / "manifest.json"
    authority = json.loads(pinned(source, JUNCTIONS))
    require((authority["route"], authority["originalObsSha256"], authority["originalTrackSha256"]) ==
            (ROUTE, OBS_SHA, EDITOR_TRACK), "Unexpected retained junction ownership source")
    _, directions = route_points(route_obs, spans, knots, authority)
    owners = {item["knot"]: item["actor"] for item in authority["actors"]}
    owned, unowned = [], []
    for state in vertices:
        knot = state["legacyKnotId"]
        actor = owners.get(knot)
        flag = state["flags"]
        require(flag == knots[knot][-1][40], "Original profile vertex flag disagrees with the exact saved branch")
        if actor is None:
            unowned.append(knot)
        else:
            require(flag == directions[actor], "Original profile junction state differs from its route owner")
            owned.append(dict(actorId=actor, legacyKnotId=knot, modernVertexId=state["sourceVertexId"], branch=flag))
    require(len(owned) == 109 and len(unowned) == 7, "Incomplete original first-save point ownership")
    return dict(authoritySha256=JUNCTIONS, owners=sorted(owned, key=lambda row: row["actorId"]),
                unownedLegacyKnotIds=sorted(unowned))


def dat_sections(data):
    require(digest(data) == DAT_SHA, "Original profile DAT hash differs")
    rules, rule_end = read_profile4(data)
    keys = ("-25:1580:127", "-25:1585:127", "60850:89003:1", "401543:3203:1")
    require(rule_end == 1534 and [(row[0], row[1]) for row in rules] == list(enumerate(keys)),
            "Unexpected DAT4 rule envelope")
    setup = driver_setup(rules, keys[0])
    settings = rules[0][4]
    require(setup["stage"] == 3 and setup["assignments"] == []
            and settings["automatic-drivers"] == settings["should-configure-camera"] == [1],
            "Unexpected original automatic Driver Setup state")
    setup.update(kuid=keys[0], automaticDrivers=True, configureCamera=True)
    entries = rules[1][4]["commands"]
    require(tuple(entries) == tuple(str(index) for index in range(12)), "Unexpected Driver Command ordering")
    commands = [dict(ordinal=int(index), kuid=label(config_key(row["kuid"])), name=row["name"])
                for index, row in entries.items()]
    cursor = 4
    blocks = []
    extents = []
    for expected in (1526, 0, 0, 0, 230, 889, 0):
        size, = struct.unpack_from("<I", data, cursor)
        start, end = cursor + 4, cursor + 4 + size
        require(size == expected and end <= len(data), "Unexpected length-prefixed DAT4 block")
        extents.append((start, end))
        blocks.append(dict(offset=start, bytes=size, sha256=digest(data[start:end])))
        cursor = end
    bank_start, bank_end = extents[4]
    require(data[bank_start:bank_start + 8] == struct.pack("<II", 8, 0),
            "Unexpected original script-library state header")
    offset, libraries = bank_start + 8, []
    while not data.startswith(RULE_BANK_TRAILER, offset):
        identity, tag, content, user, size = MEMBER.unpack_from(data, offset)
        start, end = offset + MEMBER.size, offset + MEMBER.size + size
        require(tag == b"blsg" and end <= bank_end, "Unexpected original script-library state record")
        properties = {}
        if size:
            require(data[start:start + 4] == bytes(4), "Unexpected original script-library state version")
            _, properties, stop = read_soup(data, start + 4)
            require(stop == end, "Script-library properties extend beyond their original record")
        libraries.append(dict(id=identity, kuid=packed_kuid(content, user), offset=offset,
                              bodyOffset=start, bodyBytes=size, bodySha256=digest(data[start:end]), properties=properties))
        offset = end
    require(offset + len(RULE_BANK_TRAILER) == bank_end and [r["id"] for r in libraries] == [6, 8, 10, 12],
            "Unexpected DAT4 original library census")
    return dict(version=4, blocks=blocks, preservedTail=dict(offset=cursor, bytes=len(data) - cursor,
                                                            sha256=digest(data[cursor:])),
                rules=[dict(id=r[0], kuid=r[1], offset=r[2], propertiesSha256=r[3], properties=r[4]) for r in rules],
                scriptLibraries=libraries, driverSetup=setup, driverCommands=commands)


def prepare(source, map_banks=None):
    files, source_receipt, info, missing, sidecars = first_save_members(source)
    indexes = indexed_files(files)
    route_obs = tuple(read_legacy_obs(pinned(OBS_SOURCE, OBS_SHA)))
    actors, classes = actor_index(files, indexes, route_obs)
    route_track = pinned(SOURCE, SOURCE_SHA)
    spans, cursor = bank(route_track, 12)
    knots, stop = bank(route_track, cursor + 8)
    require(stop == len(route_track), "Incomplete retained route knot bank")
    vertices = vertex_index(files, indexes, knots)
    vertex_map = None if map_banks is None else reconcile_vertex_ids(map_banks, vertices, knots)
    points = None if vertex_map is None else junction_state(vertices, route_obs, spans, knots)
    dat = dat_sections(files["profile.dat"])
    return dict(schema="trainzlab-northbay-original-first-save-state/1", profileKuid=PROFILE, routeKuid=ROUTE,
                profileName=info["username"], captureReceiptSha256=source_receipt, profileDatSha256=DAT_SHA,
                sourceMembers={key: dict(bytes=len(data), sha256=digest(data)) for key, data in sorted(files.items())},
                originalRoute=dict(obsSha256=OBS_SHA, trackSha256=SOURCE_SHA),
                trackEdits=0, omittedBackupSidecars={name: sha for name, sha in missing.items() if name not in sidecars},
                sidecars=sidecars, indexes=indexes, actorClasses=classes, actors=actors, vertexState=vertices,
                profileDat=dat, vertexIdsReconciled=vertex_map is not None, vertexIdentityMap=vertex_map,
                junctionState=points)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("snapshot", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--map-banks", type=Path)
    opts = parser.parse_args()
    require(opts.snapshot.resolve() not in opts.output.resolve().parents, "Keep output outside the original snapshot")
    if opts.map_banks is not None:
        require(opts.map_banks.resolve() not in opts.output.resolve().parents,
                "Keep output outside the original map snapshot")
    report = prepare(opts.snapshot, opts.map_banks)
    with opts.output.open("x", encoding="utf-8", newline="\n") as stream:
        json.dump(report, stream, indent=2)
        stream.write("\n")
    print(f"Joined {len(report['actors'])} actors and {len(report['vertexState'])} saved vertices")
