"""Prepare the source-backed inputs for a new Northbay TS10 editor profile."""

import argparse
from collections import Counter
from hashlib import sha256
import json
from pathlib import Path
import struct

from import_local_kuid98 import config_key, label, parse_chump
from normalize_local_route_obs98 import packed_kuid
from prepare_fresh_session_bundles98 import draft_config, editor_programs, original_wire_inputs
from probe_create_session_save_dat98 import decode
from read_legacy_route_obs98 import HEADER, TRAILER, read_legacy_obs
from verify_usa_fresh_junction_block98 import bank, decode_rows, encode_section


HERE = Path(__file__).resolve().parent
MAP = "northbay-county-ts10"
ROUTE = "44700:829045:1"
PROFILE = "970000:829045"
SOURCE = {
    "config.chump": "305de46e36df795a84a8fb26c6750b610bca0a1e618a731cf8438a5428387972",
    "mapfile.gnd": "557dcfd4e957fd5f9bffeb43f5762f5dda9457df9fbce670ba1826d4bfc0029a",
    "mapfile.obs": "4d5aa9dd2606abc394391ba6cb852644ec02beceab4ea76349037fa00b38f7eb",
    "mapfile.trk": "324c6325974d1c1710f137f9aaba1373f2a08b2bf0f491bd037386daf17be5df",
}
EDITOR_OBS = "79ee52f83d25a04f9a8dcb196e0b3931f9e9c01d03415d8eba95f0f05d5c7df5"
EDITOR_TRACK = "627a1e2a12f018e6dd2662f384cfb4731426e56cdec805ba357f1e9f3e55b7c5"
JUNCTIONS = "cadfc61cc343af799d76643e08706436efb92dbd11de86cdd2284c99557a0447"
WRITER = "217afb369791d88bd77f9c3a8b099aa9c74ba7e3a816d6c5167b183853dd8d57"
REFRESH = "2be4211a4d3ff2989e0baaf497e82d57a0f3d766ec4d227bba7c188a92cfe90e"
ENVIRONMENT = "b6ffd6711897d791edf7ef7dde3cb6eedb9de20eaffe49fa8ae19f97adaea4fa"
CATALOGUE = "ab67b0bee08c1184fb3c81b90c321e3e370926653d338ed5275e774a483e4d11"
WATER_STATE = "2fe3aea7dbf43f993390e50f3ee061258939f8654cf0abcfe6dd2f011d7ea9a7"
STOCK_EMPTY = {
    "config.chump": "ce4065d8e92ca3dabdb5661c816e3160aa49323423ce290409b241c2910fd71a",
    "profile.obs": "d8c4daf405ac605bec724afa937820363b3b2c146a6fde6369b470d28a9b53b9",
    "profile.trk": "4c9ae78837116f31db12ac3a15dfdbc195b90ef3365746787c398f443c897d7b",
    "profile.lyr": "defafa86a3adeab72152c1737100e9671cc21248ad1d74c44686e6c80d42aeaa",
    "profile.rlr": "676d1128a6d2dbc45b6df4075bf8754ce87d7781afabdfe7b9c6369fb644ee3a",
}
FRESH_DAT_CONTROLS = {
    "usa-r9": "175e22bed4e280ebebc2ebe51f8595b582d5c2dbc01833476b7326df2f0c2a1f",
    "outback-australia-r1": "b7263481d17916717a30c39a529442b026cd6c8a620bd3af8cf261978a46f78b",
    "black-forest-bionic-r6": "78da3904c36c026d50650f0fe9d8f6f81217753696106f3df58e1922411d8b2b",
    "british-built-in-r324": "df63bf8facccaecb4af52b9c37629dbf9f6da1c0f258f1d511e22554cdc458d8",
}


def digest(data):
    return sha256(data).hexdigest()


def require(condition, message):
    if not condition:
        raise ValueError(message)


def pinned(path, expected):
    data = path.read_bytes()
    require(digest(data) == expected, f"The retained input changed: {path}")
    return data


def route_points(actors, spans, knots, authority):
    source_junctions = {row.id: row for row in actors if row.tag == b"bOnj"}
    result = {}
    for claim in authority["actors"]:
        actor = source_junctions.pop(claim["actor"])
        attached = actor.subclass
        distance_bits, = struct.unpack("<I", struct.pack("<f", attached.distance))
        require((attached.handle, distance_bits, attached.forward, actor.name) ==
                (claim["routeHandle"], claim["distanceBits"], claim["forward"], claim["name"]),
                f"Northbay junction attachment differs for actor {actor.id}")
        span_tag, _, _, span = spans[attached.handle]
        endpoints = struct.unpack_from("<II", span, {b"tSkt": 4, b"rBkt": 8}[span_tag])
        knot = claim["knot"]
        knot_tag, _, _, vertex = knots[knot]
        ports = {struct.unpack_from("<I", vertex, 20 + 5 * i)[0] for i in range(4)} - {0xffffffff}
        require(knot in endpoints and knot_tag == b"xVkt" and len(vertex) == 41 and
                attached.handle in ports and len(ports) in (3, 4) and vertex[40] < len(ports) - 1,
                f"Northbay initial junction lacks its reciprocal saved knot: {actor.id}")
        result[actor.id] = vertex[40]
    require(not source_junctions and len(result) == 109 and len({a["knot"] for a in authority["actors"]}) == 109,
            "Northbay source junction population differs")
    dat_points = encode_section(result)
    require(decode_rows(dat_points) == result, "The DAT point frame failed its direct readback")
    return dat_points, result


def compare_fresh_dat_controls():
    library_empty = struct.pack("<8I", 5, 0, 0xffffffff, 16, 0xfeedceeb, 5, 0, 0xffffffff)
    common_state = bytes.fromhex("6600000001000000000000000000")
    results = {}
    for name, sha in FRESH_DAT_CONTROLS.items():
        path = HERE / f"original-create-session-{name}.dat"
        blocks, _ = decode(pinned(path, sha))
        state = blocks[3]
        require(struct.unpack_from("<4I", state) == (len(state) - 4, 0xfeedceeb, 5, 9)
                and blocks[4] == library_empty, f"The exact original fresh DAT control changed: {name}")
        cursor = 16
        observed, identities, industries = Counter(), set(), []
        while cursor < len(state) - 4:
            identity, tag, length = struct.unpack_from("<I4sI", state, cursor)
            cursor += 12
            body = state[cursor:cursor + length]
            require(identity not in identities and cursor + length <= len(state) - 4,
                    f"Duplicate or truncated original actor-state control: {name}/{identity}")
            if tag == b"DNIm":
                industries.append(dict(actorId=identity, bytes=length, sha256=digest(body)))
            else:
                require(body == common_state, f"Unexpected original fresh actor state: {name}/{identity}")
                observed[tag.decode("ascii")] += 1
            identities.add(identity)
            cursor += length
        require(state[cursor:] == b"\xff" * 4, f"Unowned DAT actor-state tail: {name}")
        results[name] = dict(profileSha256=sha, commonActorRows=dict(sorted(observed.items())),
                             industryActorRows=industries, sectionLengths=list(map(len, blocks)))
    return dict(cases=results, commonActorBodyHex=common_state.hex(), emptyLibraryBlockHex=library_empty.hex(),
                scope="Exact control-route observations, no Northbay registry membership inferred")


def verified_water_state(actors):
    receipt = json.loads(pinned(HERE / "northbay-water-dat-state-r1.json", WATER_STATE))
    require((receipt["routeKuid"], receipt["obsSha256"], receipt["sourceIndustry"],
             receipt["completeActorBodiesEmitted"], receipt["profileDatEmitted"]) ==
            (ROUTE, SOURCE["mapfile.obs"], "86661:144043:4", 0, False),
            "The source Water proof has a different route or full-body scope")
    members = receipt["sourceActorCoverage"]
    expected = {row.id: digest(row.body) for row in actors
                if row.tag == b"DNIm" and packed_kuid(row.content, row.packed_user) == "86661:144013:0"}
    require(len(members) == len(expected) == 10 and
            {row["id"]: row["obsBodySha256"] for row in members} == expected and
            all(row["wireKuid"] == "86661:144013:0" for row in members),
            "The original Water actor placement hashes differ")
    queue = receipt["initializedQueue"]
    recipe = receipt["processSuffix"]
    queue_bytes = bytes.fromhex(queue["hex"])
    recipe_bytes = bytes.fromhex(recipe["hex"])
    require(queue["nativeReencodeMatched"] and queue["stockResource"] == "-3:10004:127" and
            (len(queue_bytes), digest(queue_bytes)) == (72, queue["sha256"]) and
            (len(recipe_bytes), digest(recipe_bytes)) == (37, recipe["sha256"]) and
            recipe["output"] == dict(amount=500, ordinal=0, product="-3:10004:127"),
            "The original Water queue or process evidence differs")
    return queue_bytes, recipe_bytes, dict(receiptSha256=WATER_STATE, actorIds=sorted(expected),
                                           product="-3:10004:127", completeActorBodies=0)


def pack_verified_industry_rows(actors, source, wire_kuid, actor_count, body):
    require(source["passed"] and source["input"]["originalObsSha256"] == SOURCE["mapfile.obs"] and
            source["input"]["originalTrackSha256"] == SOURCE["mapfile.trk"],
            "Original placed state differs from the source OBS8 or TRK")
    body_sha = digest(body)
    owners = {row.id: row for row in actors if row.tag == b"DNIm" and
              packed_kuid(row.content, row.packed_user) == wire_kuid}
    ids = sorted(owners)
    expected, states = source["input"]["sourceRows"], source["actors"]
    require(len(ids) == actor_count and ids == [row["actorId"] for row in expected] == [row["actorId"] for row in states],
            "Original placed Industry DAT cohort differs")
    rows = bytearray()
    for identity, binding, state in zip(ids, expected, states):
        source_actor = owners[identity]
        frame = struct.pack("<I4sIII", identity, source_actor.tag, source_actor.content,
                            source_actor.packed_user, len(source_actor.body)) + source_actor.body
        data = bytes.fromhex(state["hex"])
        require(digest(frame) == binding["frameSha256"] and state["span"] == binding["authoredSpan"] and
                state["knotUses"] == binding["savedKnotUses"] and
                data == body and len(data) == state["bytes"] and state["sha256"] == body_sha,
                f"Original Industry DAT source, links or body differ for {identity}")
        rows.extend(struct.pack("<I4sI", identity, source_actor.tag, len(data)))
        rows.extend(data)
    return bytes(rows), ids


def verified_log_deck_state(actors):
    capture_sha = "2957f186bb1294c56f1910e0ae83be85b31ec4e0b032fc7ad59fb848973496d0"
    body_sha = "1764e0a2cd42b6f1c6d8521818da193bfdc22f1feee4b01d452bd8e80a9c2b8d"
    capture = json.loads(pinned(HERE / "northbay-log-product-registry-r40-authored-decks.json", capture_sha))
    source = capture["logDeckSourceOwner"]["nativeAuthoredDecks"]
    body = bytes.fromhex(source["actors"][0]["hex"])
    require(len(body) == 483 and digest(body) == body_sha, "Original Log Deck body differs")
    rows, ids = pack_verified_industry_rows(actors, source, "86661:144003:0", 8, body)
    return rows, dict(receiptSha256=capture_sha, actorIds=ids, bodySha256=body_sha, completeActorBodies=len(ids))


def verified_water_placement_control(actors, queue, recipe):
    capture_sha = "322513af14e1f0a17b5235cfe5b785899079807c0dcabb12d64b45b3bd359ec7"
    capture = json.loads(pinned(HERE / "northbay-water-registry-r6-isolated-graphics.json", capture_sha))
    source = capture["authoredPlacement"]
    require(capture["passed"] and capture["inputs"]["legacyBuildControl"] and
            capture["spec"] == dict(vtable="0xdea088", hasScriptClass=True, queueCount=1),
            "The Water placed-actor compatibility control differs")
    body = bytes.fromhex(source["actors"][0]["hex"])
    require(len(body) == 123 and body[14:86] == queue and body[86:] == recipe,
            "The placed Water compatibility body differs from the independently verified fragments")
    rows, ids = pack_verified_industry_rows(actors, source, "86661:144013:0", 10, body)
    return rows, dict(receiptSha256=capture_sha, actorIds=ids, bodySha256=digest(body), compatibilityControl=True)


def verified_princess_mine_state(actors):
    capture_sha = "4c57e1289d89add3daaf0db724283c49bdb25a7c41813711971c2650c4470b42"
    fragments_sha = "25819eb6cccf6c7c8fb67c76782c5471d235d8188deabc6122bbe5be4f9567ad"
    body_sha = "044619e64534d8a233a5932c952cef032a5dc89e79d3ce5198adb5c4d44b1f14"
    capture = json.loads(pinned(HERE / "northbay-princess-mine-registry-r4-texture-budget.json", capture_sha))
    fragments = json.loads(pinned(HERE / "northbay-princess-mine-dat-r2.json", fragments_sha))
    require(capture["passed"] and capture["placedLookup"]["nativeResource"] == [77573, 24156, 4] and
            capture["spec"] == dict(vtable="0xdea088", hasScriptClass=True, queueCount=1),
            "The original Princess Mine placement and source revision differ")
    source = capture["authoredPlacement"]
    body = bytes.fromhex(source["actors"][0]["hex"])
    require(len(body) == 123 and digest(body) == body_sha and
            all(body[start:end] == bytes.fromhex(fragments[key]["hex"]) for key, start, end in
                (("queue", 14, 86), ("filter", 70, 86), ("process", 86, 123))),
            "The complete Princess Mine body differs from the independent native fragments")
    rows, ids = pack_verified_industry_rows(actors, source, "77573:24156:3", 1, body)
    return rows, dict(receiptSha256=capture_sha, fragmentsSha256=fragments_sha, actorIds=ids,
                      bodySha256=body_sha, completeActorBodies=len(ids))


def verified_gossen_orebin_state(actors):
    capture_sha = "5a992733ebd17d5b5347af17a025024124cf13e5cbdaa115b7b1fdc1fb75667f"
    body_sha = "2dbf68d42ac60d746823a7f438883ed7eb381bf28cdae906adc1aea2cb10e739"
    capture = json.loads(pinned(HERE / "northbay-gossen-orebin-registry-r1.json", capture_sha))
    require(capture["passed"] and capture["placedLookup"]["nativeResource"] == [77573, 24159, 3] and
            capture["spec"] == dict(vtable="0xdea088", hasScriptClass=True, queueCount=1),
            "The original Gossen OreBin placement and source revision differ")
    source = capture["authoredPlacement"]
    body = bytes.fromhex(source["actors"][0]["hex"])
    require(len(body) == 147 and digest(body) == body_sha and body[9] == 0,
            "The original Gossen pre-tick actor body differs")
    rows, ids = pack_verified_industry_rows(actors, source, "77573:24159:2", 5, body)
    return rows, dict(receiptSha256=capture_sha, actorIds=ids, bodySha256=body_sha,
                      preTickActorBodies=len(ids), initializedChildProperties=False)


INITIALIZED_INDUSTRIES = {
    "gossen-orebin": ("northbay-gossen-orebin-registry-r2-queued-activation.json",
        "84f17b334654a2514fb3b57dbbe3f12c1277ddd7df6827f619cb1b4131cec0f8", "77573:24159:2", [77573, 24159, 3], 5, 1, 1272,
        "16aed365ae2b510b8c058a7fdf582ab2b2481d25184569b38acd5879d40e53c1"),
    "tng-coal-mine": ("northbay-tng-coal-mine-registry-r3-activated.json",
        "2466199cde293a2d85cf492ea3e7c05f366552ac17101b8bd9dbc77d2f0aac27", "77573:24155:2", [77573, 24155, 2], 2, 1, 1234,
        "310799099e138efa0428eaa7cf78761305e212d7591cab4bfe47be447a23f441"),
    "old-lucky-mill": ("northbay-old-lucky-mill-registry-r1-queued-activation.json",
        "bd1938be3b05ecc4b20d7cd404704cb93098fcc514dedfe28ead3b87666f19ec", "77573:24103:4", [77573, 24103, 4], 1, 22, 7728,
        "767bbc761ce935116e20d8834401c6cb5d9e37b38b77976542e1f0a13d118a4e"),
}


def verified_initialized_industry(actors, fixture):
    filename, capture_sha, wire, selected, actor_count, queues, size, body_sha = fixture
    capture = json.loads(pinned(HERE / filename, capture_sha))
    source = capture["authoredPlacement"]
    activation = source["scriptActivation"]
    before, after = activation["before"], activation["after"]
    body = bytes.fromhex(source["actors"][0]["hex"])
    require(capture["passed"] and capture["placedLookup"]["nativeResource"] == selected and
            capture["spec"] == dict(vtable="0xdea088", hasScriptClass=True, queueCount=queues) and
            activation["coordinator"]["entry"] == "0x779248" and
            activation["coordinator"]["state"]["status"] == "executed" and
            len(before) == len(after) == len({row["instance"] for row in after.values()}) == actor_count and
            all(row["instance"] == "0x0" for row in before.values()) and
            all(row["instance"] != "0x0" and row["nodeFlags"] & 15 == 7 and row["scriptDispatchGuard"] == 0
                for row in after.values()) and
            sum(event.get("signature") == "$void@TrainzGameObject::Init(Asset)" for event in activation["dispatch"]) == actor_count and
            len(body) == size and digest(body) == body_sha and body[9] == 1,
            f"Original lifecycle or initialized actor state differs for {wire}")
    rows, ids = pack_verified_industry_rows(actors, source, wire, actor_count, body)
    return rows, dict(receiptSha256=capture_sha, actorIds=ids, bodySha256=body_sha,
                      initializedChildProperties=True, initializations=len(ids))


def verified_tng_coal_mine_state(actors):
    capture_sha = "e103797ad83c099a3e7ef38f3c6dc5a5d9b195d76d6747f72b117371048154b3"
    fragments_sha = "9cb37553dff7f976227950f718a27e0632d0a249dfdadb6230a626e2501dcdf2"
    body_sha = "96e68ebe8eaf73a025ba36854b1b7311faff0ed57cbb74d04c01a07f62b58ad7"
    capture = json.loads(pinned(HERE / "northbay-tng-coal-mine-registry-r2.json", capture_sha))
    fragments = json.loads(pinned(HERE / "northbay-tng-coal-mine-dat-r2.json", fragments_sha))
    require(capture["passed"] and capture["placedLookup"]["nativeResource"] == [77573, 24155, 2] and
            capture["spec"] == dict(vtable="0xdea088", hasScriptClass=True, queueCount=1),
            "The original TNG Coal Mine placement and source revision differ")
    source = capture["authoredPlacement"]
    body = bytes.fromhex(source["actors"][0]["hex"])
    require(len(body) == 131 and digest(body) == body_sha and body[9] == 0 and
            all(body[start:end] == bytes.fromhex(fragments[key]["hex"]) for key, start, end in
                (("queue", 14, 94), ("filter", 70, 94), ("process", 94, 131))),
            "The original TNG body differs from the independent native fragments")
    rows, ids = pack_verified_industry_rows(actors, source, "77573:24155:2", 2, body)
    return rows, dict(receiptSha256=capture_sha, fragmentsSha256=fragments_sha, actorIds=ids,
                      bodySha256=body_sha, preTickActorBodies=len(ids), initializedChildProperties=False)


def verified_default_actor_state(actors):
    root = HERE / "northbay-jbom-dat-membership-r1"
    capture_sha = "e35ae4271a65ac2c9e3b375a1387ddd438396d9d27e3e0f0e7f7a80dfe129b5a"
    capture = json.loads(pinned(root / "receipt.json", capture_sha))
    members = capture["combinedMembership"]
    fixture = capture["defaultRowFixture"]
    require(capture["routeKuid"] == ROUTE and capture["sourceObsSha256"] == SOURCE["mapfile.obs"] and
            members == dict(included=288, excluded=22038, unresolved=0) and
            fixture["path"] == "typed-default-actor-records.bin" and fixture["rows"] == 251,
            "Northbay's complete native membership/default controls differ")
    data = pinned(root / fixture["path"], fixture["sha256"])
    original_tags = {row.id: row.tag for row in actors}
    ids, at = [], 0
    while at < len(data):
        identity, tag, size = struct.unpack_from("<I4sI", data, at)
        require(original_tags.get(identity) == tag and size in (14, 22),
                f"Original typed default row differs for {identity}")
        ids.append(identity)
        at += 12 + size
    require(at == len(data) == fixture["bytes"] and ids == fixture["actorIds"] == sorted(set(ids)),
            "The verified original typed default sequence differs")
    return data, dict(receiptSha256=capture_sha, rows=len(ids), membership=members, scope=fixture["stateScope"])


def prepare(source, assets):
    raw = {name: pinned(source / name, sha) for name, sha in SOURCE.items()}
    route_config = parse_chump(raw["config.chump"])
    require(label(config_key(route_config["kuid"])) == ROUTE, "This source map is not Northbay TS10")
    actors = list(read_legacy_obs(raw["mapfile.obs"]))
    counts = Counter(row.tag.decode("ascii") for row in actors)
    editor_obs = HERE / "northbay-obs8-editor-bank-r1/derived/route/mapfile.obs"
    editor_trk = HERE / "northbay-native-geometry98/authored_route.trk"
    pinned(editor_obs, EDITOR_OBS)
    track = pinned(editor_trk, EDITOR_TRACK)
    spans, cursor = bank(track, 12)
    knots, end = bank(track, cursor + 8)
    require((len(spans), len(knots), end) == (2017, 2391, len(track)), "Incomplete Northbay track banks")
    junction = json.loads(pinned(HERE / "northbay-junction-source-r526-r3/manifest.json", JUNCTIONS))
    require((junction["route"], junction["originalObsSha256"], junction["originalTrackSha256"]) ==
            (ROUTE, SOURCE["mapfile.obs"], EDITOR_TRACK), "Northbay junction ledger source mismatches")
    points, directions = route_points(actors, spans, knots, junction)

    originals = original_wire_inputs()
    require({key: digest(value) for key, value in originals.items()} == STOCK_EMPTY,
            "The retained original empty profile members changed")
    layer = HERE / "northbay-legacy-editor-banks-r1/derived/session/profile.lyr"
    source_layer = pinned(layer, STOCK_EMPTY["profile.lyr"])
    draft = draft_config(originals["config.chump"], 829045, ROUTE)
    profile = parse_chump(draft)
    require((label(config_key(profile["kuid"])), label(config_key(profile["map-kuid"])),
             label(config_key(profile["kuid-table"]["0"]))) == (PROFILE + ":0", ROUTE, ROUTE),
            "The new draft's native map identity did not round trip")

    save = json.loads(pinned(HERE / "r316-create-session-dat-original.json", WRITER))
    refresh = json.loads(pinned(HERE / "r317-create-session-refresh-native.json", REFRESH))
    environment = json.loads(pinned(HERE / "northbay-world-environment-original-r529.json", ENVIRONMENT))
    require((environment["groundSha256"], environment["configSha256"]) ==
            (SOURCE["mapfile.gnd"], SOURCE["config.chump"]), "Northbay lighting and geographic environment differ")
    empty_clock = bytes.fromhex(save["clockWriterHex"])
    empty_rules = bytes.fromhex(refresh["afterClear"][0]["initialHex"])
    require(len(empty_rules) == 32 and digest(empty_rules) == refresh["afterClear"][0]["sha256"] and
            len(empty_clock) == 20 and digest(empty_clock) == refresh["afterClear"][5]["sha256"] and
            refresh["afterClear"][2]["bytes"] == 0, "Retained empty rules, train or time evidence differs")

    catalogue = assets / "catalog/m5/compiled-sessions.json"
    pinned(catalogue, CATALOGUE)
    templates = editor_programs(assets)
    water_queue, water_recipe, water_evidence = verified_water_state(actors)
    deck_rows, deck_evidence = verified_log_deck_state(actors)
    water_rows, water_control = verified_water_placement_control(actors, water_queue, water_recipe)
    princess_rows, princess_evidence = verified_princess_mine_state(actors)
    gossen_rows, gossen_evidence = verified_gossen_orebin_state(actors)
    initialized = {name: verified_initialized_industry(actors, fixture)
                   for name, fixture in INITIALIZED_INDUSTRIES.items()}
    tng_rows, tng_evidence = verified_tng_coal_mine_state(actors)
    default_rows, default_evidence = verified_default_actor_state(actors)
    outputs = {
        "session/config.chump": draft,
        "session/profile.obs": HEADER + TRAILER,
        "session/profile.trk": originals["profile.trk"],
        "session/profile.lyr": source_layer,
        "session/profile.rlr": originals["profile.rlr"],
        "evidence/profile-dat-rule-block.bin": empty_rules,
        "evidence/profile-dat-point-block.bin": points,
        "evidence/profile-dat-clock.bin": empty_clock,
        "evidence/water-dat-queue.bin": water_queue,
        "evidence/water-dat-process-suffix.bin": water_recipe,
        "evidence/log-deck-dat-rows.bin": deck_rows,
        "evidence/water-dat-compatibility-rows.bin": water_rows,
        "evidence/princess-mine-dat-rows.bin": princess_rows,
        "evidence/gossen-orebin-dat-rows.bin": gossen_rows,
        "evidence/tng-coal-mine-dat-rows.bin": tng_rows,
        "evidence/typed-default-actor-records.bin": default_rows,
    }
    outputs.update({f"evidence/{name}-initialized-rows.bin": recorded[0] for name, recorded in initialized.items()})
    summary = dict(schema="trainzlab-northbay-fresh-editor-profile-inputs/1", map=MAP, routeKuid=ROUTE,
                   profileKuid=PROFILE, runtimeSessionId="fresh-session-" + MAP,
                   originalProfileKuid=None, completeDat=False, originalSource=str(source),
                   sourceMembers=SOURCE, editorObsSha256=EDITOR_OBS, editorTrkSha256=EDITOR_TRACK,
                   identityCeilings=dict(actor=max(row.id for row in actors), span=max(spans), knot=max(knots)),
                   sourceActorClasses=dict(sorted(counts.items())),
                   initialPointState=dict(owners=len(directions), directions=dict(sorted(Counter(directions.values()).items())),
                                          attachmentLedgerSha256=JUNCTIONS),
                   initialEnvironment=dict(groundSha256=environment["groundSha256"],
                                           keyWordsSha256=environment["keysSha256"], latitude=environment["latitude"],
                                           clockWordSha256=digest(empty_clock)),
                   editorCatalogue=dict(path="catalog/m5/compiled-sessions.json", sha256=CATALOGUE,
                                        programKeys={group: [row["programKey"] for row in rows]
                                                     for group, rows in templates.items()},
                                        emptyProfileContactCatalogSha256=digest(b"{}")),
                   freshDatControls=compare_fresh_dat_controls(),
                   outputs={path: dict(bytes=len(data), sha256=digest(data)) for path, data in outputs.items()},
                   datSections=[
                       dict(index=0, owner="session rule registry", verifiedEmpty=True,
                            bytes=len(empty_rules), sha256=digest(empty_rules)),
                       dict(index=1, owner="junction state", verifiedSourcePoints=len(directions),
                            bytes=len(points), sha256=digest(points)),
                       dict(index=2, owner="session train controls", verifiedEmpty=True, bytes=0),
                       dict(index=3, owner="route actor state", resolved=False, waterEvidence=water_evidence,
                            princessMineEvidence=princess_evidence, gossenOreBinEvidence=gossen_evidence,
                            initializedIndustryEvidence={name: recorded[1] for name, recorded in initialized.items()},
                            tngCoalMineEvidence=tng_evidence, defaultActorEvidence=default_evidence),
                       dict(index=4, owner="route script-library state", resolved=False),
                       dict(index=5, owner="clock owner", bytes=len(empty_clock), sha256=digest(empty_clock)),
                   ])
    return outputs, summary


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("source", "assets", "output"):
        parser.add_argument(name, type=Path)
    args = parser.parse_args()
    source, assets, output = (path.resolve() for path in (args.source, args.assets, args.output))
    require(not output.exists() and all(parent not in (output, *output.parents) for parent in (source, assets)),
            "Use a fresh output outside the original map and installed assets")
    outputs, receipt = prepare(source, assets)
    for name, data in outputs.items():
        destination = output / name
        destination.parent.mkdir(parents=True, exist_ok=True)
        with destination.open("xb") as stream:
            stream.write(data)
    with (output / "receipt.json").open("x", encoding="utf-8", newline="\n") as stream:
        json.dump(receipt, stream, indent=2)
        stream.write("\n")
    print(f"Prepared {len(outputs)} Northbay inputs and verified {receipt['initialPointState']['owners']} native point rows.")


if __name__ == "__main__":
    main()
