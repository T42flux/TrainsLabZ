"""Recover installed Classic mesh prototypes and fit mounted geometry to source rails."""

from collections import defaultdict
from hashlib import sha256
import json
import math

from build57_attachments import read_tlsp, sample
from import_local_kuid98 import checked_key, folder_key, label
from native_attachments import TRACKSIDE_TAGS


DRAW_TAGS = {"sbom", "JBOm", "bOgs", "2Ost", "bOnj"}
ATTACHED = {tag.decode("ascii") for tag in TRACKSIDE_TAGS}


def digest(path):
    return sha256(path.read_bytes()).hexdigest()


def read(path):
    return json.loads(path.read_bytes())


def model_sources(stock, *, folders, wanted=None, include_assembly=False, resolve_signal_offsets=False):
    models = defaultdict(list)
    script_types = defaultdict(list)
    evidence = []
    for folder in folders:
        route = stock / "maps" / folder
        names = ("scenery.bin", "source_scenery.json", "scenery_assembly.json",
                 "source_attachments.json", "trackside_scripts.json")
        evidence.extend((f"maps/{folder}/{name}", digest(route / name)) for name in names)
        placed, strings = read_tlsp((route / "scenery.bin").read_bytes())
        assembly = read(route / "scenery_assembly.json")["assets"]
        attachments = {row["recordOffset"]: row for row in read(route / "source_attachments.json")["instances"]}
        for row in read(route / "trackside_scripts.json")["objects"]:
            if row["kind"] in ("signal", "trackside", "trackmark", "trigger"):
                script_types[row["asset"]["kuid"]].append({key: row[key] for key in
                    ("kind", "class", "asset", "script", "native_slots") if key in row})

        for row in read(route / "source_scenery.json")["records"]:
            indices, tag, raw = row["placementIndices"], row["tag"], row["kuid"]
            if not indices or tag not in DRAW_TAGS or raw not in assembly:
                continue
            asset = assembly[raw]
            asset_dir = asset["directory"].replace("\\", "/")
            key = folder_key(asset_dir.rsplit("/", 1)[-1])
            if key is None or "speedtree" in json.dumps(asset).casefold():
                continue
            if wanted is not None and (label(key), tag) not in wanted:
                continue
            mount = attachments.get(row["recordOffset"])
            if tag in ATTACHED:
                owner = (mount or {}).get("resolvedAsset")
                if owner is None or checked_key(
                        owner["user"], owner["content"], owner["version"]) != key:
                    continue
                if "trackside" not in mount and not (resolve_signal_offsets and tag == "bOgs"
                                                      and owner.get("configSha256")):
                    continue
            parts = [placed[index] for index in indices]
            own = {part["meshId"]: part for part in asset["meshes"]}
            if any(row[0] not in own or own[row[0]].get("parent") is not None or own[row[0]].get("nightMesh") or
                   row[1:6] != parts[0][1:6] for row in parts):
                continue
            name = strings[parts[0][6]]
            if name != asset["name"] or any(strings[row[6]] != name for row in parts):
                continue
            models[(label(key), tag)].append(dict(
                prototype=folder, assetName=name, meshes=[row[0] for row in parts],
                geometry=asset_dir, archive=asset["archive"],
                trackside=mount.get("trackside") if tag in ATTACHED else None,
                configSha256=mount["resolvedAsset"]["configSha256"] if tag in ATTACHED else None,
            ))
            if include_assembly:
                models[(label(key), tag)][-1]["assembly"] = asset
    selected = {}
    for identity, candidates in models.items():
        signatures = {(tuple(row["meshes"]), row["assetName"], row["trackside"], row["configSha256"])
                      for row in candidates}
        if len(signatures) == 1:
            selected[identity] = candidates[0]
    return selected, script_types, dict(evidence)


def fitted_mount(row, model, vertices, links, paths):
    import numpy as np

    source = row["coordinate"]
    handle, distance, forward = (source[field] for field in ("handle", "distance", "forward"))
    link = links[handle]
    if link["class_"] != "rail":
        return None
    path = paths[str(handle)]
    ends = vertices[[path[0], path[-1]]]
    a, b = np.asarray(link["a"]), np.asarray(link["b"])
    if not (np.linalg.norm(ends[0] - a) <= .01 and np.linalg.norm(ends[1] - b) <= .01 or
            np.linalg.norm(ends[0] - b) <= .01 and np.linalg.norm(ends[1] - a) <= .01):
        return None
    center, direction, length = sample(vertices, path, link, distance, forward)
    if distance > length + .01:
        return None
    right = np.array([-direction[2], 0, direction[0]])
    width = np.linalg.norm(right)
    if width <= 1e-9:
        return None
    position = (center + right * (model["trackside"] / width)).tolist()
    yaw = math.degrees(math.atan2(-direction[0], -direction[2]))
    return position, yaw, center.tolist()
