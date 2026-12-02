"""Adapt the original Classic OBS8 reader to the shared scene actor and attachment fields."""

from hashlib import sha256
import math
import struct

from classic_map_names98 import records, track_coordinate
from import_local_kuid98 import scalar
from normalize_local_route_obs98 import packed_kuid
from read_legacy_route_obs98 import LegacyTrackside, read_legacy_obs


NULL_RESOURCE = "-1:4294967295:127"
PROVIDER_SCHEMA = "trainzlab-classic-trackside-provider-bindings/1"


def obs8_actor_rows(raw):
    """Yield the same actor fields as the shared OBS9 adapter without changing the source bank."""
    for (offset, tag, end), original in zip(records(raw), read_legacy_obs(raw), strict=True):
        identity, = struct.unpack_from("<I", raw, offset - 4)
        if tag != original.tag or identity != original.id:
            raise ValueError(f"The original OBS8 actor boundaries disagree at {offset}")
        wire = packed_kuid(original.content, original.packed_user)
        pose = struct.unpack_from("<7I", original.actor_wire, 1)
        h, v, x, y, z, yaw, pitch, roll = struct.unpack_from("<hh6f", original.actor_wire, 1)
        subclass = offset + 16 + original.subclass_offset
        native = original.subclass
        coordinate = None
        if isinstance(native, LegacyTrackside):
            coordinate = track_coordinate(raw, {"tracksideOffset": subclass}, end)
            if (coordinate["handle"], coordinate["distance"], coordinate["forward"]) != (
                    native.handle, native.distance, native.forward):
                raise ValueError(f"The typed OBS8 coordinate differs from its source actor {identity}")
        yield dict(recordId=identity, recordOffset=offset, tag=tag.decode("ascii"),
                   kuid=wire, name=original.name, sourcePoseWords=pose,
                   sourceBodySha256=sha256(original.body).hexdigest(),
                   subclassOffset=subclass, position=(h * 720.0 + x, z, -(v * 720.0 + y)),
                   yaw=math.degrees(yaw), canUseYawOnly=pitch == 0 and roll == 0,
                   coordinate=coordinate)


def merge_obs8_attachments(ledger, actors):
    """Complete the original attached source census while retaining all existing mounted rows."""
    existing = {row["recordOffset"]: row for row in ledger["instances"] if row.get("bank") != "session" and
                row.get("native_source_member") != "session/profile.obs"}
    updated = []
    for actor in actors:
        coordinate = actor["coordinate"]
        if coordinate is None:
            continue
        offset = actor["recordOffset"]
        current = existing.get(offset)
        wire = actor["kuid"]
        source = dict(recordOffset=offset, recordId=actor["recordId"], tag=actor["tag"], sourceKuid=wire,
                      kuid=wire.rsplit(":", 1)[0], name=actor["name"], position=actor["position"],
                      rotation=actor["yaw"], **coordinate)
        if current is None:
            handle, distance, forward = (coordinate[field] for field in ("handle", "distance", "forward"))
            updated.append(dict(source, resolvedHandle=handle, resolvedDistance=distance,
                                resolvedForward=forward, resolvedPosition=actor["position"], yaw=actor["yaw"],
                                placementIndices=[], positionSource="original OBS8 attachment"))
            continue
        for name in ("recordId", "tag", "sourceKuid", "name", "handle", "distance", "forward", "sourceOffset"):
            if name in current and current[name] != source[name]:
                raise ValueError(f"Retained OBS8 attachment {offset} disagrees in {name}")
        existing[offset] = {**source, **current}
    originals = [existing.get(row["recordOffset"], row) if row.get("bank") != "session" and
                 row.get("native_source_member") != "session/profile.obs" else row for row in ledger["instances"]]
    return {**ledger, "instances": [*originals, *updated]}, len(updated)


def validate_trackside_provider_bindings(document, route_kuid, obs, track, actors):
    """Load explicit provider choices scoped to one original route and prepared track bank."""
    if (document["schema"] != PROVIDER_SCHEMA or document["routeKuid"] != route_kuid or
            document["originalObsSha256"] != sha256(obs).hexdigest() or
            document["originalTrackSha256"] != sha256(track).hexdigest()):
        raise ValueError("Trackside provider choices belong to another route source")
    used = {row["kuid"] for row in actors}
    choices = {}
    for wire, approved in document["providers"].items():
        if wire == NULL_RESOURCE or wire not in used:
            raise ValueError(f"Trackside provider choice has no concrete original actor: {wire}")
        try:
            owner, content, revision = (int(part) for part in approved.split(":"))
            old_owner, old_content, old_revision = (int(part) for part in wire.split(":"))
        except (AttributeError, ValueError) as exc:
            raise ValueError(f"Invalid full Trackside provider KUID for {wire}") from exc
        if (approved != f"{owner}:{content}:{revision}" or (owner, content) != (old_owner, old_content) or
                not old_revision <= revision <= 127):
            raise ValueError(f"Trackside provider must retain content and an allowed revision: {wire} -> {approved}")
        choices[wire] = approved
    return choices


def verify_obs8_trackside_policy(policy, map_id, route_kuid, obs, track, actors):
    """Verify actor policy from a retained approved catalogue against the complete OBS8 source."""
    route = policy["maps"][map_id]
    if (policy["schema"] != "original-track-direction-assets/1" or route["routeKuid"] != route_kuid or
            route["originalObsSha256"] != sha256(obs).hexdigest() or
            route["originalTrackSha256"] != sha256(track).hexdigest()):
        raise ValueError("Trackside policy does not identify the original Classic route")
    actor_by_id = {row["recordId"]: row for row in actors if row["tag"] == "2Ost"}
    choices = {}
    for row in route["instances"]:
        actor, wire, approved = (row[key] for key in ("actor", "wireKuid", "approvedKuid"))
        source = actor_by_id.pop(actor)
        coordinate = source["coordinate"]
        distance, = struct.unpack_from("<I", obs, coordinate["sourceOffset"] + 8)
        start = source["subclassOffset"]
        offset = source["recordOffset"]
        end = offset + 16 + struct.unpack_from("<I", obs, offset + 12)[0]
        subclass = obs[start:end]
        if (row["key"] != f"native:route:{actor}" or row["tag"] != "2Ost" or row["recordOffset"] != offset or
                wire != source["kuid"] or row["name"] != source["name"] or row["handle"] != coordinate["handle"] or
                row["distanceBits"] != distance or row["forward"] != coordinate["forward"] or
                tuple(row.get("originalPoseWords", row.get("sourcePoseWords"))) != source["sourcePoseWords"] or
                row.get("rawPosition", row.get("worldPosition")) != list(source["position"]) or
                row["subclassHex"] != subclass.hex() or row["subclassSha256"] != sha256(subclass).hexdigest() or
                row["primaryWindowWords"] != coordinate.get("legacyRangeWords")):
            raise ValueError(f"Approved Trackside row differs from original Classic actor {actor}")
        if approved is None:
            if wire != NULL_RESOURCE or row["role"] != "nullResource" or any(
                    row[key] is not None for key in ("kind", "scriptClass", "specSearchLimitMask")):
                raise ValueError(f"Approved Trackside null selector differs for actor {actor}")
        else:
            old, new = (tuple(map(int, key.split(":"))) for key in (wire, approved))
            if wire == NULL_RESOURCE or old[:2] != new[:2] or old[2] > new[2]:
                raise ValueError(f"Approved Trackside selects a different asset for actor {actor}")
            asset = policy["assets"][approved]
            cfg = asset["config"]
            kind, script, speed = (scalar(cfg, key) for key in ("kind", "class", "speedlimit"))
            if script in ("TrackMark", "Trigger") and kind == "scenery":
                role = script.lower()
            elif script is None and kind == "mospeedboard":
                role = "crossingBoard" if speed is None else "speedboard"
            elif script is None and kind == "scenery":
                role = "decoration"
            else:
                raise ValueError(f"Unreviewed Trackside kind or class for actor {actor}")
            if (row["kind"] != kind or row["scriptClass"] != script or row["role"] != role or
                    row["specSearchLimitMask"] != asset["initializedSearchLimitMask"]):
                raise ValueError(f"Approved Trackside role differs from its asset for actor {actor}")
        choices[actor] = (approved, row["role"])
    if actor_by_id:
        raise ValueError("Approved Trackside policy omits original Classic actors")
    return choices
