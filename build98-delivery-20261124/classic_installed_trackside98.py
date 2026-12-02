"""Reconcile saved Classic mount poses with the portable stock Trackside catalogue."""

from copy import deepcopy
from base64 import b64decode
import gzip
from hashlib import sha256
import json
import math
import struct

from import_local_kuid98 import scalar


KIND = "installedTracksidePlacements"
SCHEMA = "trainzlab-classic-installed-trackside-placements/1"
PLACEMENTS = "scenery.bin"
ATTACHMENTS = "source_attachments.json"
SCENERY = "source_scenery.json"
REGISTRY = "trackside_scripts.json"
ORIGINAL = ("native-source/route/mapfile.obs", "authored_route.trk")
SOURCE_FIELDS = ("recordOffset", "tag", "sourceKuid", "handle", "distance", "forward")
RELATIVE = "catalogues/installed-trackside-placements.json"
PASSIVE_PACKS = {
    "track-speedboards98": "track-speedboards98/entries.json.gz",
    "track-decorations98": "track-decorations98/entries.json.gz",
    "track-objects98/main": "track-objects98/main.json.gz",
}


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


def append_passive_trackside(directory, map_id, stock, actors, projections, config_paths, resolve_configs):
    """Append source-projected passive mounts to an authenticated installed Trackside bank."""
    def effective(name):
        return (directory / name).read_bytes()

    bank = retained_installed_trackside(directory, map_id, effective)
    if bank is None:
        raise ValueError("Passive Trackside supplement requires an existing installed Trackside bank")
    first = bank["first"] + len(bank["placements"])
    source = {actor["recordOffset"]: actor for actor in actors}
    attachments, scenery = (json.loads(effective(name)) for name in (ATTACHMENTS, SCENERY))
    mounts = {row["recordOffset"]: row for row in attachments["instances"]}
    scene = {row["recordOffset"]: row for row in scenery["records"]}
    indices = sorted(part for row in scene.values() for part in row["placementIndices"])
    if indices != list(range(first)):
        raise ValueError("The original route mapping does not exclusively describe the existing Trackside scene")

    models = {}
    for pack, relative in PASSIVE_PACKS.items():
        raw = (stock / "catalog" / relative).read_bytes()
        payload = json.loads(gzip.decompress(raw))
        if payload["schema"] != "trainzlab-shared-track-objects/1":
            raise ValueError("Unknown installed Trackside pack: " + relative)
        pack_hash = sha256(raw).hexdigest()
        for row in payload["entries"]:
            if (row.get("attachment") or {}).get("tag") == "2Ost" and not row["scripts"] and row["meshIds"]:
                identity = struct.unpack_from("<II", b64decode(row["record"], validate=True), 8)
                key = (row["kuid"], identity)
                models.setdefault(key, (row, pack, pack_hash))

    pins = {tuple(map(int, document["kuid"].split(":"))): document["configSha256"] for document in projections}
    proofs = {}
    configs, _, _ = resolve_configs(config_paths, pins.keys(), config_pins=pins, source_bytes=proofs)
    recovered = set()
    for document in projections:
        wire = document["kuid"]
        key = tuple(map(int, wire.split(":")))
        if (document["schema"] != "trainzlab-classic-attachment-projection/1" or document["tag"] != "2Ost" or
                document["obsSha256"] != bank["original"][ORIGINAL[0]] or document["trackSha256"] != bank["original"][ORIGINAL[1]] or
                key not in configs or document["configSha256"] != proofs[key][1]["sha256"] or not document["mounts"]):
            raise ValueError(f"Passive Trackside projection differs from the original OBS, TRK or config for {wire}")
        config, _ = configs[key]
        kuid = wire.rsplit(":", 1)[0]
        user, content, revision = key
        packed_author = user & 0xffffffff if user < 0 else user | (revision << 24)
        model, pack, pack_hash = models[(kuid, (content, packed_author))]
        file = scalar(config, "asset-filename")
        speed = scalar(config, "speedlimit")
        side = scalar(config, "trackside")
        kind = scalar(config, "kind")
        if (kind not in ("scenery", "mospeedboard") or scalar(config, "script") is not None or scalar(config, "class") is not None or
                model["offset"] != side or document["trackside"] != side or
                not isinstance(file, str) or {value.casefold() for value in model["meshFiles"]} != {file.casefold() + ".im"} or
                (kind == "mospeedboard") != ("speedboard" in model) or
                (kind == "mospeedboard" and struct.pack("<f", speed) != struct.pack("<f", model["speedboard"]["speedMps"])) or
                model.get("source", {}).get("configSha256", document["configSha256"]) != document["configSha256"]):
            raise ValueError(f"Installed model differs from original passive Trackside config {wire}")
        packs = bank.setdefault("packs", {})
        if packs.setdefault(pack, pack_hash) != pack_hash:
            raise ValueError("Existing Trackside poses pin a different installed pack")

        for pose in document["mounts"]:
            offset = pose["recordOffset"]
            actor, owner, mount = source[offset], scene[offset], mounts[offset]
            coord = actor["coordinate"]
            if (offset in recovered or actor["tag"] != "2Ost" or actor["kuid"] != wire or
                    actor["recordId"] != pose["actor"] or actor["recordId"] != owner["recordId"] or coord is None or
                    (mount["tag"], mount["sourceKuid"], mount["kuid"]) != ("2Ost", wire, kuid) or
                    mount["placementIndices"] or owner["placementIndices"] or
                    coord["handle"] != pose["sourceHandle"] or mount["handle"] != coord["handle"] or
                    coord["forward"] != pose["sourceForward"] or mount["forward"] != coord["forward"] or
                    struct.pack("<f", pose["sourceDistance"]) != struct.pack("<f", coord["distance"]) or
                    struct.pack("<f", mount["distance"]) != struct.pack("<f", coord["distance"]) or
                    not math.isfinite(pose["yaw"]) or
                    any(len(pose[name]) != 3 or not all(map(math.isfinite, pose[name])) for name in ("centre", "position"))):
                raise ValueError(f"Passive Trackside projection differs from original actor at {offset}")
            recovered.add(offset)
            indices = []
            for mesh, digest in zip(model["meshIds"], model["meshGeometrySha256"], strict=True):
                index = bank["first"] + len(bank["placements"])
                indices.append(index)
                bank["placements"].append(dict(index=index, kuid=wire, assetName=model["name"], pack=pack,
                                               mesh=mesh, meshSha256=digest, position=pose["position"], yaw=pose["yaw"]))
            owner["placementIndices"] = indices
            mount.update(placementIndices=indices, assetName=model["name"], trackside=side, center=pose["centre"],
                         resolvedPosition=pose["position"], yaw=pose["yaw"], positionSource="native span traversal",
                         resolvedAsset=dict(user=user, content=content, version=revision,
                                            configSha256=document["configSha256"]))
    attachments["unresolved"] = [row for row in attachments["unresolved"] if row["recordOffset"] not in recovered]
    attachments["placedPieces"] = sum(len(row["placementIndices"]) for row in attachments["instances"])
    edits = {name: (json.dumps(document, ensure_ascii=True, separators=(",", ":"), allow_nan=False) + "\n").encode()
             for name, document in ((ATTACHMENTS, attachments), (SCENERY, scenery), (RELATIVE, bank))}
    return edits, first, bank["first"] + len(bank["placements"]) - first
