"""Reconcile saved Classic mount poses with the portable stock Trackside catalogue."""

from copy import deepcopy
import gzip
from hashlib import sha256
import json
import math
import struct


KIND = "installedTracksidePlacements"
SCHEMA = "trainzlab-classic-installed-trackside-placements/1"
PLACEMENTS = "scenery.bin"
ATTACHMENTS = "source_attachments.json"
SCENERY = "source_scenery.json"
REGISTRY = "trackside_scripts.json"
ORIGINAL = ("native-source/route/mapfile.obs", "authored_route.trk")
SOURCE_FIELDS = ("recordOffset", "tag", "sourceKuid", "handle", "distance", "forward")
RELATIVE = "catalogues/installed-trackside-placements.json"


def retained_installed_trackside(directory, map_id, effective):
    declaration_path = directory / "route-catalogues.json"
    if not declaration_path.is_file():
        return None
    declaration = json.loads(declaration_path.read_bytes())
    entry = declaration["catalogues"].get(KIND)
    if entry is None:
        return None
    if entry["file"] != RELATIVE:
        raise ValueError("Invalid installed Trackside projection path")
    raw = (directory / RELATIVE).read_bytes()
    bank = json.loads(raw)
    tag, revision, first = struct.unpack_from("<4sII", effective(PLACEMENTS))
    originals = {name: sha256(effective(name)).hexdigest() for name in ORIGINAL}
    if (sha256(raw).hexdigest() != entry["sha256"] or bank["schema"] != SCHEMA or bank["map"] != map_id or
            (tag, revision, first) != (b"TLSP", 2, bank["first"]) or bank["original"] != originals):
        raise ValueError("Rebuild the installed Trackside projection from its original scene before changing the base placement bank")
    return bank


def prepare_installed_trackside(map_id, effective, reference, projections=()):
    """Project already verified mounts onto the same original OBS and TRK.

    The reference supplies original-derived poses and expected asset ownership.
    Render mesh indices are obtained from the portable pack at runtime.
    """
    for name in ORIGINAL:
        if effective(name) != (reference / name).read_bytes():
            raise ValueError("Installed trackside reference belongs to another original route: " + name)
    attachments, scenery, registry = (json.loads(effective(name)) for name in (ATTACHMENTS, SCENERY, REGISTRY))
    original_mounts, original_scenery, original_registry = (
        json.loads((reference / name).read_bytes()) for name in (ATTACHMENTS, SCENERY, REGISTRY))
    original = {row["recordOffset"]: row for row in original_mounts["instances"]}
    scene = {row["recordOffset"]: row for row in scenery["records"]}
    witness = {row["recordOffset"]: row for row in original_scenery["records"]}
    scripts = {row.get("native_source_id"): row for row in original_registry["objects"]
               if row.get("native_source_member") == "route/mapfile.obs"}
    occupied = {row["id"] for row in registry["objects"]}
    pack_path = "catalog/track-signals98/entries.json.gz"
    packed = (reference.parent.parent / pack_path).read_bytes()
    catalogue = json.loads(gzip.decompress(packed))
    if catalogue["schema"] != "trainzlab-shared-track-objects/1":
        raise ValueError("Expected the installed original Trackside catalogue")
    models = {row["kuid"]: row for row in catalogue["entries"]}
    tag, version, first = struct.unpack_from("<4sII", effective(PLACEMENTS))
    if (tag, version) != (b"TLSP", 2):
        raise ValueError("Unknown exact base scenery format")
    mounted = []
    recovered = set()
    projected = {pose["recordOffset"]: (document, pose) for document in projections
                 if document["schema"] == "trainzlab-classic-attachment-projection/1"
                 for pose in document["mounts"]}
    for row in attachments["instances"]:
        offset = row["recordOffset"]
        prior = original.get(offset)
        model = models.get(row["kuid"])
        if row["placementIndices"] or model is None:
            continue
        current = scene[offset]
        if offset in projected:
            document, pose = projected[offset]
            if (document["kuid"] != row["sourceKuid"] or document["trackside"] != model["offset"] or
                    document["tag"] != row["tag"] or model["attachment"]["tag"] != row["tag"] or
                    pose["actor"] != current["recordId"] or pose["sourceHandle"] != row["handle"] or
                    struct.pack("<f", pose["sourceDistance"]) != struct.pack("<f", row["distance"]) or
                    pose["sourceForward"] != row["forward"] or not math.isfinite(pose["yaw"]) or
                    any(len(pose[k]) != 3 or not all(map(math.isfinite, pose[k])) for k in ("position", "centre"))):
                raise ValueError(f"Installed Trackside model differs from original projected actor at {offset}")
            if len(model["scripts"]) != 1:
                raise ValueError(f"Projected installed Trackside actor at {offset} needs a unique script")
            script_id = f"native:route:{current['recordId']}"
            if script_id in occupied:
                raise ValueError(f"Duplicate projected Trackside owner {script_id}")
            user, content, revision = map(int, document["kuid"].split(":"))
            row["resolvedAsset"] = dict(user=user, content=content, version=revision, configSha256=document["configSha256"])
            prior = dict(assetName=model["name"], trackside=model["offset"], center=pose["centre"],
                         resolvedPosition=pose["position"], yaw=pose["yaw"], positionSource="native span traversal")
            script = dict(deepcopy(model["scripts"][0]), id=script_id, native_source_member="route/mapfile.obs",
                          native_source_id=current["recordId"], host={}, world_pos=pose["position"], yaw=pose["yaw"])
        else:
            if prior is None or not prior["placementIndices"]:
                continue
            old = witness[offset]
            if (any(row[key] != prior[key] for key in SOURCE_FIELDS) or
                    any(current[key] != old[key] for key in ("recordId", "sourceBodySha256", "sourceKuid", "tag")) or
                    prior["placementIndices"] != old["placementIndices"]):
                raise ValueError(f"Original Trackside occurrence changed at {offset}")
            if len(model["meshIds"]) != len(prior["placementIndices"]) or \
                    prior.get("trackside") != model["offset"] or prior.get("assetName") != model["name"]:
                continue
            script = scripts.get(current["recordId"])
            if script is None or script["asset"]["kuid"] != row["kuid"] or script["id"] in occupied:
                continue
            script_sig = {key: script[key] for key in ("class", "asset", "script", "kind")}
            if not any(all(entry.get(key) == value for key, value in script_sig.items()) for entry in model["scripts"]):
                continue
        if not model["meshIds"]:
            raise ValueError(f"Empty installed Trackside model at {offset}")
        indices = list(range(first + len(mounted), first + len(mounted) + len(model["meshIds"])))
        current["placementIndices"] = indices
        row.update({key: prior[key] for key in ("assetName", "trackside", "center", "resolvedPosition", "yaw", "positionSource")})
        row["placementIndices"] = indices
        bound_script = deepcopy(script)
        bound_script["host"].update(source_handle=row["resolvedHandle"], source_distance=row["resolvedDistance"],
            source_forward=row["resolvedForward"], facing=1 if row["resolvedForward"] else -1)
        registry["objects"].append(bound_script)
        occupied.add(bound_script["id"])
        for index, mesh, sha in zip(indices, model["meshIds"], model["meshGeometrySha256"], strict=True):
            mounted.append(dict(index=index, kuid=row["sourceKuid"], assetName=model["name"], mesh=mesh,
                                meshSha256=sha, position=row["resolvedPosition"], yaw=row["yaw"]))
        recovered.add(offset)
    if not mounted:
        return None, {}, dict(actors=0, placements=0)
    attachments["unresolved"] = [row for row in attachments["unresolved"] if row["recordOffset"] not in recovered]
    attachments["placedPieces"] = sum(len(row["placementIndices"]) for row in attachments["instances"])
    changes = {name: (json.dumps(content, ensure_ascii=True, separators=(",", ":"), allow_nan=False) + "\n").encode()
               for name, content in ((ATTACHMENTS, attachments), (SCENERY, scenery), (REGISTRY, registry))}
    result = dict(schema=SCHEMA, map=map_id, packSha256=sha256(packed).hexdigest(), first=first,
                  original={name: sha256(effective(name)).hexdigest() for name in ORIGINAL}, placements=mounted)
    return result, changes, dict(actors=len(recovered), placements=len(mounted))
