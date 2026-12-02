"""Prepare route-local Classic crossing, turntable and fixed track ownership."""

from collections import Counter
from hashlib import sha256
import json
import math
import struct

from classic_map_names98 import HEADER8, HEADER9, TRAILER9, records
from normalize_local_route_obs98 import packed_kuid
from normalize_local_route_track98 import validate_trk
from read_legacy_route_obs98 import LegacyCompound, read_legacy_obs
from source_semantics62 import _array, _base, decode_special


CROSSINGS = "crossing_data.json"
SPECIAL = "special_records.json"
CROSSING_SCHEMA = "trainzlab-crossing-data/1"


def digest(data):
    return sha256(data).hexdigest()


def encoded(value):
    return (json.dumps(value, ensure_ascii=True, separators=(",", ":"), allow_nan=False) + "\n").encode()


def graph_source(track):
    _, frames = validate_trk(track)
    links, knots = {}, {}
    for tag, offset, identity in frames:
        if tag in ("tSkt", "rBkt"):
            a, b = struct.unpack_from("<2I", track, offset + (20 if tag == "tSkt" else 24))
            content, author = struct.unpack_from("<II", track, offset + 4)
            links[identity] = dict(kind=tag, kuid=packed_kuid(content, author).rsplit(":", 1)[0],
                                   knotA=a, knotB=b)
        elif tag == "xVkt":
            h, v, x, y, z = struct.unpack_from("<hh3f", track, offset + 20)
            knots[identity] = (h * 720.0 + x, z, -(v * 720.0 + y))
    return links, knots


def outlets_from_arrays(indices, handles, states, links):
    if not handles or len(set(handles)) != len(handles) or len(indices) != 2 * len(handles):
        raise ValueError("Compound has empty, duplicate or incomplete source outlets")
    endpoints = []
    for index, handle in enumerate(handles):
        pair = [states[i][0] for i in indices[2 * index:2 * index + 2] if i < len(states)]
        if handle not in links or pair != [links[handle]["knotA"], links[handle]["knotB"]]:
            raise ValueError(f"Compound outlet {handle} differs from its source TRK endpoints")
        endpoints.append(dict(handle=handle, knots=pair))
    return endpoints


def crossing_source(obs, offset, end, links):
    body = obs[offset + 16:end]
    pose, at = _base(body)
    if at + 4 > len(body) or struct.unpack_from("<I", body, at)[0] != 0:
        raise ValueError(f"Unexpected crossing header at OBS offset {offset}")
    indices, at = _array(body, at + 4)
    handles, at = _array(body, at)
    states, at = _array(body, at, 2)
    if body[at:] != b"\xff" * 4 or any(state[1] != 1 for state in states):
        raise ValueError(f"Unexpected crossing trigger words at OBS offset {offset}")
    return dict(pose, outlets=outlets_from_arrays(indices, handles, states, links), knotStates=states)


def fixed_track_source(obs, offset, end, links):
    body = obs[offset + 16:end]
    pose, at = _base(body)
    if at + 4 > len(body) or struct.unpack_from("<I", body, at)[0] != 0:
        raise ValueError(f"Unexpected fixed track header at OBS offset {offset}")
    indices, at = _array(body, at + 4)
    handles, at = _array(body, at)
    states, at = _array(body, at, 2)
    if at != len(body):
        raise ValueError(f"Unexpected fixed track trailer at OBS offset {offset}")
    outlets = outlets_from_arrays(indices, handles, states, links)
    if any(links[handle]["kind"] != "tSkt" for handle in handles):
        raise ValueError(f"Fixed track has a foreign stretch class at OBS offset {offset}")
    uses = Counter(knot for outlet in outlets for knot in outlet["knots"])
    if len(dict(states)) != len(states) or dict(states) != uses:
        raise ValueError(f"Fixed track knot-use counts differ for the actor at OBS offset {offset}")
    return dict(pose, classification="fixedtrack", outlets=outlets, knotStates=states)


def compound_source(obs, links):
    """Enumerate complete supported source banks with exact compound memberships."""
    output = []
    if obs.startswith(HEADER9) and obs.endswith(TRAILER9):
        end = len(HEADER9)
        count = 0
        for offset, tag, end in records(obs):
            count += 1
            if tag not in (b"bOtt", b"rCbo", b"TXFm"):
                continue
            identity, = struct.unpack_from("<I", obs, offset - 4)
            wire = packed_kuid(*struct.unpack_from("<II", obs, offset + 4))
            if tag == b"TXFm":
                decoded = fixed_track_source(obs, offset, end, links)
            elif tag == b"bOtt":
                decoded = decode_special(obs, offset, tag, end, links)
            else:
                decoded = crossing_source(obs, offset, end, links)
            output.append(dict(decoded, offset=offset, recordId=identity, tag=tag.decode("ascii"),
                               sourceKuid=wire, kuid=wire.rsplit(":", 1)[0]))
        if end != len(obs) - len(TRAILER9):
            raise ValueError("Classic compound scan did not reach the exact OBS9 trailer")
    elif obs.startswith(HEADER8):
        count = 0
        for (offset, tag, _), actor in zip(records(obs), read_legacy_obs(obs), strict=True):
            count += 1
            if tag != b"bOtt":
                continue
            compound = actor.subclass
            if not isinstance(compound, LegacyCompound):
                raise ValueError("Expected an original OBS8 turntable compound")
            states = [list(row) for row in compound.knot_uses]
            outlets = outlets_from_arrays(compound.vertices, compound.stretches, states, links)
            h, v, x, y, z, yaw, *_ = struct.unpack_from("<hh6f", actor.actor_wire, 1)
            wire = packed_kuid(actor.content, actor.packed_user)
            output.append(dict(classification="turntable", offset=offset, recordId=actor.id, tag="bOtt",
                               sourceKuid=wire, kuid=wire.rsplit(":", 1)[0], name=actor.name,
                               position=[h * 720.0 + x, z, -(v * 720.0 + y)], rotationRad=yaw,
                               yawDeg=math.degrees(yaw) % 360, outlets=outlets, knotStates=states,
                               runtimeSupported=False))
    else:
        raise ValueError("Expected an original Classic OBS8 or OBS9")
    seen = set()
    for row in output:
        if not row["outlets"] or any(not math.isfinite(x) for x in (*row["position"], row["yawDeg"])):
            raise ValueError(f"Invalid compound pose or ownership for actor {row['recordId']}")
        refs = [outlet["handle"] for outlet in row["outlets"]]
        if len(refs) != len(set(refs)) or seen.intersection(refs):
            raise ValueError(f"Compound track ownership repeats for actor {row['recordId']}")
        seen.update(refs)
        if row["tag"] == "bOtt":
            knots = Counter(knot for outlet in row["outlets"] for knot in outlet["knots"])
            if len(dict(row["knotStates"])) != len(row["knotStates"]) or dict(row["knotStates"]) != knots:
                raise ValueError(f"Turntable knot-use counts differ for actor {row['recordId']}")
    return output, count


def stock_crossings(assets, obs_pin, track_pin):
    donor = stock_crossing_projection(assets, obs_pin, track_pin)
    return donor[:2] if donor else (None, None)


def stock_crossing_projection(assets, obs_pin, track_pin):
    manifest = assets / "manifest.json"
    if not manifest.is_file() or "catalog" not in (document := json.loads(manifest.read_bytes())):
        return None
    stock = (assets / document["catalog"]).resolve().parent.parent
    for descriptor_path in sorted((stock / "maps").glob("*/surveyor-content.json")):
        descriptor = json.loads(descriptor_path.read_bytes())
        if descriptor.get("schema") != "trainslabz-surveyor-content/1":
            continue
        members = {row["path"]: row["sha256"] for row in descriptor["files"]}
        base = descriptor_path.parent.relative_to(stock).as_posix()
        crossing = f"{base}/{CROSSINGS}"
        if (members.get(descriptor.get("sceneObs")) != obs_pin or
                members.get(f"{base}/authored_route.trk") != track_pin or crossing not in members):
            continue
        data = (stock / crossing).read_bytes()
        if digest(data) != members[crossing]:
            raise ValueError("The installed crossing projection differs from its Surveyor descriptor")
        return data, members[crossing], stock, descriptor_path.parent, members
    return None


def project_installed_crossing_meshes(donor, crossing_data, changes, effective, scenery, sources):
    from build57_attachments import read_tlsp
    from prepare_classic_scene_models98 import appended_placements

    envelope, _, stock, source, pins = donor
    if envelope != crossing_data:
        return
    needed = ("source_scenery.json", "source_attachments.json", "scenery_assembly.json")
    proof = {}
    for name in needed:
        path = source / name
        data = path.read_bytes()
        if digest(data) != pins.get(path.relative_to(stock).as_posix()):
            raise ValueError("Installed crossing mesh source differs from the pinned Surveyor content: " + name)
        proof[name] = json.loads(data)
    def crosses(rows):
        return {row["recordOffset"]: row for row in rows if row["tag"] == "rCbo" and route_bank(row)}

    original = crosses(proof["source_scenery.json"]["records"])
    attachments = crosses(proof["source_attachments.json"]["instances"])
    source_assets = proof["scenery_assembly.json"]["assets"]
    target_attachments = json.loads(effective("source_attachments.json"))
    target_mounts = crosses(target_attachments["instances"])
    own = crosses(scenery["records"])
    raw = effective("scenery.bin")
    placed, names = read_tlsp(raw)
    named = {name: index for index, name in enumerate(names)}
    new_strings, parts = [], []
    assembly = json.loads(effective("scenery_assembly.json"))
    for row in sources:
        offset, kuid = row["offset"], row["kuid"]
        entry = source_assets[kuid]
        old, mount = original[offset], attachments[offset]
        if own[offset]["placementIndices"]:
            continue
        meshes = [part["meshId"] for part in entry["meshes"]]
        if (old["recordId"] != row["recordId"] or old["kuid"] != kuid or
                mount["placementIndices"] != old["placementIndices"] or len(meshes) != len(old["placementIndices"]) or
                (kuid in assembly["assets"] and assembly["assets"][kuid] != entry)):
            raise ValueError("Installed crossing mesh placements differ from their original actor")
        name = entry["name"]
        if name not in named:
            named[name] = len(names) + len(new_strings)
            new_strings.append(name)
        first = len(placed) + len(parts)
        parts.extend((mesh, mount["resolvedPosition"], mount["yaw"], named[name]) for mesh in meshes)
        indices = list(range(first, len(placed) + len(parts)))
        own[offset]["placementIndices"] = indices
        target_mounts[offset].update(mount, placementIndices=indices)
        assembly["assets"][kuid] = entry
    if parts:
        target_attachments["placedPieces"] = sum(len(row["placementIndices"]) for row in target_attachments["instances"])
        changes.update({"scenery.bin": appended_placements(raw, len(placed), len(names), parts, new_strings),
                        "scenery_assembly.json": encoded(assembly), "source_scenery.json": encoded(scenery),
                        "source_attachments.json": encoded(target_attachments)})


def matching_crossing(row, source, links):
    if (row["kuid"] != source["kuid"] or row["trigger_pairs"] != source["knotStates"] or
            len(row["pos_gl"]) != 3 or math.dist(row["pos_gl"], source["position"]) > .002 or
            abs(row["rot_deg"] - source["yawDeg"]) > .001):
        return False
    actual = [(item["handle"], item["knotA"], item["knotB"], item["kind"], item["kuid"])
              for item in row["attached"]]
    expected = [(item["handle"], *item["knots"], links[item["handle"]]["kind"], links[item["handle"]]["kuid"])
                for item in source["outlets"]]
    return actual == expected


def route_bank(row):
    return row.get("bank") != "session" and row.get("native_source_member") != "session/profile.obs"


def crossing_attachments(attachments, sources):
    route = [row for row in attachments if route_bank(row)]
    by_offset = {row["offset"]: row for row in sources}
    if len(route) != len(sources) or {row["recordOffset"] for row in route} != by_offset.keys():
        raise ValueError("Crossing attachment ledger differs from the original OBS population")
    for row in route:
        original = by_offset[row["recordOffset"]]
        if row["kuid"] != original["kuid"] or math.dist(row["resolvedPosition"], original["position"]) > .002:
            raise ValueError(f"Crossing attachment differs from original actor {original['recordId']}")
    return by_offset


def project_crossings(attachments, by_offset, graph, links, knots):
    if graph is None or any(not route_bank(row) for row in attachments):
        return None
    projected = []
    fitted = {row["handle"]: row for row in json.loads(graph)["links"]}
    for row in attachments:
        source = by_offset[row["recordOffset"]]
        attached = []
        for outlet in source["outlets"]:
            handle = outlet["handle"]
            native = links[handle]
            model = fitted.get(handle)
            a, b = (knots[knot] for knot in outlet["knots"])
            if model is None or not model.get("class_"):
                return None
            if (any(model[key] != native[key] for key in ("kind", "kuid", "knotA", "knotB")) or
                    math.dist(model["a"], a) > .002 or math.dist(model["b"], b) > .002):
                raise ValueError(f"Crossing fitted track class does not join source handle {handle}")
            attached.append(dict(native, handle=handle, rail=model["class_"] == "rail", a=a, b=b,
                                 mid=[(x + y) * .5 for x, y in zip(a, b)]))
        if not any(link["rail"] for link in attached):
            return None
        projected.append(dict(kuid=source["kuid"], pos_gl=source["position"], rot_deg=source["yawDeg"],
                              attached=attached, trigger_pairs=source["knotStates"]))
    return projected


def mounted_shapes(effective, sources, route_rows):
    placements = effective("scenery.bin")
    assembly = effective("scenery_assembly.json")
    if not sources or placements is None or assembly is None:
        return {}
    if len(placements) < 16:
        raise ValueError("Compiled compound placement bank is truncated")
    tag, revision, count = struct.unpack_from("<4sII", placements)
    if tag != b"TLSP" or revision != 2 or len(placements) < 16 + 28 * count:
        raise ValueError("Unknown or truncated compiled compound placement bank")
    assets = json.loads(assembly)["assets"]
    mounted = {}
    for source in sources:
        asset = assets.get(source["kuid"], {})
        indices = route_rows[source["offset"]]["placementIndices"]
        if not indices or not asset:
            continue
        if any(not 0 <= index < count for index in indices):
            raise ValueError(f"Compound actor {source['recordId']} has an invalid compiled placement index")
        if asset.get("sourceKuid", source["sourceKuid"]) != source["sourceKuid"]:
            raise ValueError(f"Compound assembly owner differs for actor {source['recordId']}")
        actual = [struct.unpack_from("<I", placements, 12 + 28 * index)[0] for index in indices]
        owned = {row["meshId"] for row in asset["meshes"]}
        if set(actual) <= owned:
            mounted[source["recordId"]] = actual
    return mounted


def prepare_compound_scene(assets, directory, route_kuid, obs, track, scene_changes=None, layout=None):
    """Return map-relative metadata bytes and ownership/shape coverage."""
    def effective(name):
        if name in changes:
            return changes[name]
        if scene_changes is not None and name in scene_changes:
            return scene_changes[name]
        path = directory / name
        return path.read_bytes() if path.is_file() else None

    changes = {}
    obs_pin, track_pin = digest(obs), digest(track)
    links, knots = graph_source(track)
    source, actors = compound_source(obs, links)
    source_by_offset = {row["offset"]: row for row in source}
    scenery = json.loads(effective("source_scenery.json") or b'{"records":[]}')
    route_rows = {row["recordOffset"]: row for row in scenery["records"]
                  if row["tag"] in ("bOtt", "rCbo", "TXFm") and route_bank(row)}
    if route_rows.keys() != source_by_offset.keys() or len(source_by_offset) != len(source):
        raise ValueError("Compound scenery ledger differs from the original OBS population")
    for offset, row in route_rows.items():
        original = source_by_offset[offset]
        if (row["recordId"], row["tag"], row["kuid"]) != (
                original["recordId"], original["tag"], original["kuid"]):
            raise ValueError(f"Compound scenery owner differs at original OBS offset {offset}")
        if row["tag"] == "TXFm" and row.get("sourceKuid") != original["sourceKuid"]:
            raise ValueError(f"Fixed track scene owner has the wrong original revision at OBS offset {offset}")

    gaps = []
    table_data = effective(SPECIAL)
    special = json.loads(table_data) if table_data is not None else []
    retained_rows = [row for row in special
                     if row.get("classification") in ("turntable", "fixedtrack") and route_bank(row)]
    retained = {row["offset"]: row for row in retained_rows}
    if len(retained) != len(retained_rows):
        raise ValueError("Retained compound metadata repeats an original actor")
    tables, crossings, fixed_tracks = [], [], []
    for row in source:
        if row["tag"] == "rCbo":
            crossings.append(row)
            continue
        (tables if row["tag"] == "bOtt" else fixed_tracks).append(row)
        old = retained.pop(row["offset"], None)
        if old is None:
            special.append(row)
        elif any(old.get(key) != row[key] for key in ("classification", "recordId", "offset", "kuid", "outlets",
                                                       "knotStates", "position")):
            raise ValueError(f"Retained compound metadata differs for actor {row['recordId']}")
        elif row["tag"] == "TXFm" and (old.get("tag"), old.get("sourceKuid")) != ("TXFm", row["sourceKuid"]):
            raise ValueError(f"Retained fixed-track identity differs for actor {row['recordId']}")
    if retained:
        raise ValueError("Retained compound metadata has no original actor")
    if layout is not None and tables:
        from classic_turntable_meshes98 import mount_turntable_meshes

        shape_changes, mounted_tables = mount_turntable_meshes(assets, layout, track_pin,
            [(row, route_rows[row["offset"]]) for row in special if row.get("classification") == "turntable" and route_bank(row)],
            scenery, effective, encoded, digest)
        changes.update(shape_changes)
    else:
        mounted_tables = []
    if table_data is None or json.loads(table_data) != special:
        changes[SPECIAL] = encoded(special)

    attachments = [row for row in json.loads(effective("source_attachments.json") or b'{"instances":[]}')["instances"]
                   if row["tag"] == "rCbo"]
    by_offset = crossing_attachments(attachments, crossings)
    crossing_data = effective(CROSSINGS)
    stock_pin = None
    if crossing_data is None and crossings:
        crossing_data, stock_pin = stock_crossings(assets, obs_pin, track_pin)
    if crossing_data is not None:
        doc = json.loads(crossing_data)
        original_rows = doc["instances"]
        if (doc["schema"] != CROSSING_SCHEMA or len(original_rows) != len(attachments) or
                not all(matching_crossing(row, by_offset[attachment["recordOffset"]], links) if route_bank(attachment)
                        else row["kuid"] == attachment["kuid"] and
                        math.dist(row["pos_gl"], attachment["resolvedPosition"]) <= .002
                        for row, attachment in zip(original_rows, attachments, strict=True))):
            raise ValueError("Retained crossing metadata differs from original attachment order or compound arrays")
        if stock_pin is not None:
            changes[CROSSINGS] = crossing_data
        if crossings and any(not route_rows[row["offset"]]["placementIndices"] for row in crossings):
            donor = stock_crossing_projection(assets, obs_pin, track_pin)
            if donor is not None:
                project_installed_crossing_meshes(donor, crossing_data, changes, effective, scenery, crossings)
        for row in crossings:
            if row["kuid"] not in doc["assets"]:
                gaps.append(dict(actor=row["recordId"], kuid=row["sourceKuid"], reason="crossing animation unavailable"))
    else:
        projection = project_crossings(attachments, by_offset, effective("link_handles.json"), links, knots) if attachments else []
        if projection is not None:
            changes[CROSSINGS] = encoded(dict(schema=CROSSING_SCHEMA, routeKuid=route_kuid,
                sourceObsSha256=obs_pin, originalActorCount=actors, crossingSources=len(crossings),
                assets={}, instances=projection))
        elif any(not route_bank(row) for row in attachments):
            gaps.append(dict(reason="retained session crossing projection is unavailable"))
        reason = "crossing animation unavailable" if projection is not None else "crossing track-class projection unavailable"
        gaps.extend(dict(actor=row["recordId"], kuid=row["sourceKuid"], reason=reason) for row in crossings)

    mounted = mounted_shapes(effective, source, route_rows)
    owners = []
    for row in source:
        meshes = mounted.get(row["recordId"], [])
        owners.append(dict(actor=row["recordId"], kind=row["tag"], kuid=row["sourceKuid"],
                           handles=[outlet["handle"] for outlet in row["outlets"]], placedParts=len(meshes),
                           meshIds=meshes))
        if not meshes:
            gaps.append(dict(actor=row["recordId"], kuid=row["sourceKuid"], reason="compiled shape placement unavailable"))
    return changes, dict(originalObsSha256=obs_pin, originalTrackSha256=track_pin, actors=actors,
                         turntables=len(tables), crossings=len(crossings), fixedTracks=len(fixed_tracks),
                         owners=owners, mountedTurntables=mounted_tables,
                         installedCrossingSha256=stock_pin, gaps=gaps)
