"""Fit verified installed Trackside mesh pieces onto their original Classic rail owners."""

from collections import Counter
from hashlib import sha256
import json
import math
import struct

from build57_attachments import read_tlsp
from classic_mesh_prototypes98 import fitted_mount, model_sources
from import_local_kuid98 import scalar
from prepare_classic_scene_models98 import ASSEMBLY, PLACEMENTS, SOURCE, appended_placements, same_provider



ATTACHMENTS = "source_attachments.json"
REGISTRY = "trackside_scripts.json"
RAIL_FILES = ("track.bin", "curve_geometry.json", "link_handles.json")


def prepare_attached_scene(assets, directory, actors, config_paths, resolve_configs, scene_changes, projections=()):
    def data(name):
        return scene_changes[name] if name in scene_changes else (directory / name).read_bytes()

    mounts = json.loads(data(ATTACHMENTS))
    scene = json.loads(data(SOURCE))
    indices = {row["recordOffset"]: row for row in scene["records"]}
    source = {actor["recordOffset"]: actor for actor in actors if actor["coordinate"] is not None}
    projected = {}
    if projections:
        obs = sha256(data("native-source/route/mapfile.obs")).hexdigest()
        track_hash = sha256(data("authored_route.trk")).hexdigest()
        for document in projections:
            schema = document["schema"]
            if schema == "trainzlab-classic-junction-projection/1":
                tag = "bOnj"
            elif schema == "trainzlab-classic-attachment-projection/1" and document["tag"] == "bOgs":
                tag = document["tag"]
                if not isinstance(document["configSha256"], str) or len(document["configSha256"]) != 64:
                    raise ValueError("Prepared signal projection needs its original config hash")
            else:
                raise ValueError("Unknown Classic attachment projection")
            if document["obsSha256"] != obs or document["trackSha256"] != track_hash:
                raise ValueError("Prepared attachment projection differs from its original OBS/TRK")
            for pose in document["mounts"]:
                offset = pose["recordOffset"]
                actor = source.get(offset)
                if (offset in projected or actor is None or actor["tag"] != tag or
                        actor["recordId"] != pose["actor"] or actor["kuid"] != document["kuid"]):
                    raise ValueError("Duplicate or foreign source in the prepared Junction projection")
                projected[offset] = (pose, document)
    todo = [row for row in mounts["instances"] if row["tag"] in ("2Ost", "bOnj", "bOgs") and not row["placementIndices"]]
    if not todo:
        return {}, dict(admittedActors=0, addedParts=0, unresolved=[])
    if any(not (directory / name).is_file() for name in RAIL_FILES):
        return {}, dict(pending="Prepared rail coordinates are needed to place undrawn Trackside actors", actors=len(todo))

    manifest_path = assets / "manifest.json"
    manifest = json.loads(manifest_path.read_bytes()) if manifest_path.is_file() else {}
    if "catalog" not in manifest:
        return {}, dict(pending="An installed mesh catalogue is needed to render undrawn Trackside actors", actors=len(todo))
    catalogue = (assets / manifest["catalog"]).resolve()
    stock = catalogue.parent.parent
    stock_manifest = json.loads((stock / "manifest.json").read_bytes())
    required = (PLACEMENTS, ASSEMBLY, SOURCE, ATTACHMENTS, REGISTRY)
    donors = [row["id"] for row in stock_manifest["maps"]
              if all((stock / "maps" / row["id"] / member).is_file() for member in required)]
    wanted = {(row["sourceKuid"], row["tag"]) for row in todo}
    prototypes, bindings, pins = model_sources(stock, folders=donors, wanted=wanted, include_assembly=True,
                                               resolve_signal_offsets=True)
    by_key = {}
    for (wire, _), model in prototypes.items():
        by_key.setdefault(tuple(map(int, wire.split(":"))), []).append(model["assembly"])
    source_bytes = {}
    configs, archives, errors = resolve_configs(config_paths, by_key.keys(), source_bytes=source_bytes,
        accept=lambda key, origin: any(same_provider(asset, origin) for asset in by_key[key])) if by_key else ({}, {}, [])

    track = data("track.bin")
    magic, version, vertex_count = struct.unpack_from("<4sII", track)
    if (magic, version) != (b"TLTR", 4) or len(track) < 12 + 12 * vertex_count:
        raise ValueError("Classic mount projection requires a prepared TLTR v4 graph")
    vertices = None
    links = {link["handle"]: link for link in json.loads(data("link_handles.json"))["links"]}
    paths = json.loads(data("curve_geometry.json"))["paths"]
    raw = data(PLACEMENTS) if PLACEMENTS in scene_changes or (directory / PLACEMENTS).is_file() else struct.pack("<4sIII", b"TLSP", 2, 0, 0)
    placed, strings = read_tlsp(raw)
    assembly = (json.loads(data(ASSEMBLY)) if ASSEMBLY in scene_changes or (directory / ASSEMBLY).is_file() else
                dict(schema="source-scenery-assembly/1", assets={}, instances=[], unresolved=[]))
    mesh_header = json.loads(catalogue.read_bytes())["meshes"]
    with (catalogue.parent / mesh_header).open("rb") as stream:
        tag, version, mesh_count = struct.unpack("<4sII", stream.read(12))
    if (tag, version) != (b"TLCM", 1):
        raise ValueError("Unknown installed mesh catalogue geometry format")
    registry = json.loads(data(REGISTRY))
    occupied = {row["id"] for row in registry["objects"]}
    named = {name: index for index, name in enumerate(strings)}
    new_strings, parts, recovered = [], [], []
    unresolved = Counter()
    registry_changed = False
    for mount in todo:
        offset, kuid, wire = (mount[field] for field in ("recordOffset", "kuid", "sourceKuid"))
        actor, ledger = source[offset], indices[offset]
        if (actor["kuid"] != wire or actor["tag"] != mount["tag"] or ledger["recordId"] != actor["recordId"] or
                ledger["placementIndices"] or any(mount[k] != actor["coordinate"][k] for k in ("handle", "forward", "distance"))):
            raise ValueError(f"Unplaced attachment ledger differs from original actor at {offset}")
        model = prototypes.get((wire, actor["tag"]))
        fields = tuple(map(int, wire.split(":")))
        config, origin = configs.get(fields, ({}, ""))
        asset = model["assembly"] if model else None
        side = scalar(config, "trackside")
        if (asset is None or not same_provider(asset, origin) or not isinstance(side, (int, float)) or
                not math.isfinite(side) or source_bytes[fields][1]["sha256"] != model["configSha256"] or
                (model["trackside"] is not None and side != model["trackside"]) or asset.get("attachmentEntries") or
                any(not 0 <= mesh < mesh_count for mesh in model["meshes"])):
            unresolved[(wire, actor["tag"], "exact installed attachment mesh/config unavailable")] += 1
            continue
        if kuid in assembly["assets"] and assembly["assets"][kuid] != asset:
            unresolved[(wire, actor["tag"], "existing assembly differs from the installed prototype")] += 1
            continue
        position_source = "original saved track coordinate and installed offset"
        if offset in projected:
            witness, document = projected[offset]
            if (document["trackside"] != side or document.get("configSha256", model["configSha256"]) != model["configSha256"] or
                    witness["sourceHandle"] != mount["handle"] or
                    struct.pack("<f", witness["sourceDistance"]) != struct.pack("<f", mount["distance"]) or
                    witness["sourceForward"] != mount["forward"] or witness["displayHandle"] not in links or
                    not math.isfinite(witness["yaw"]) or
                    any(len(witness[name]) != 3 or any(not math.isfinite(value) for value in witness[name])
                        for name in ("position", "centre"))):
                raise ValueError("Prepared Junction projection differs from its original coordinate and asset offset")
            pose = witness["position"], witness["yaw"], witness["centre"]
            position_source = "original saved track coordinate and native span traversal"
        else:
            pose = None
            handle = mount["handle"]
            if handle in links and str(handle) in paths:
                if vertices is None:
                    import numpy as np

                    vertices = np.frombuffer(track, dtype="<f4", count=3 * vertex_count, offset=12).reshape(-1, 3)
                pose = fitted_mount(actor, {"trackside": side}, vertices, links, paths)
            if pose is None:
                unresolved[(wire, actor["tag"], "original attachment does not fit a prepared rail path")] += 1
                continue
        position, yaw, center = pose
        name = model["assetName"]
        if name not in named:
            named[name] = len(strings) + len(new_strings)
            new_strings.append(name)
        first = len(placed) + len(parts)
        parts.extend((mesh, position, yaw, named[name]) for mesh in model["meshes"])
        owned = list(range(first, len(placed) + len(parts)))
        ledger["placementIndices"] = owned
        mount.update(placementIndices=owned, assetName=name, trackside=side, center=center, resolvedPosition=position,
                     yaw=yaw, positionSource=position_source,
                     resolvedAsset=dict(user=fields[0], content=fields[1], version=fields[2],
                                        configSha256=model["configSha256"], archive=model["archive"], directory=model["geometry"]))
        assembly["assets"][kuid] = asset
        recovered.append(offset)
        key = f"native:route:{actor['recordId']}"
        definitions = bindings.get(kuid, [])
        # Runtime aliases with authored Trigger/TrackMark state are handled by the window builder.
        compatible = [row for row in definitions if row["kind"] in ("signal", "trackside")]
        signatures = {json.dumps(row, sort_keys=True) for row in compatible}
        if actor["tag"] == "bOgs" and len(signatures) == 1 and key not in occupied:
            registry["objects"].append(dict(compatible[0], id=key, native_source_member="route/mapfile.obs",
                native_source_id=actor["recordId"], world_pos=position, yaw=yaw,
                host=dict(source_handle=mount["resolvedHandle"], source_distance=mount["resolvedDistance"],
                          facing=1 if mount["resolvedForward"] else -1)))
            registry_changed = True
    report = dict(admittedActors=len(recovered), addedParts=len(parts), configArchives=archives, configErrors=errors[:20],
                  donorMembers=pins if recovered else {}, unresolved=[dict(kuid=k, tag=t, reason=r, actors=n)
                      for (k, t, r), n in sorted(unresolved.items())])
    if not parts:
        return {}, report
    recovered_set = set(recovered)
    mounts["unresolved"] = [row for row in mounts["unresolved"] if row["recordOffset"] not in recovered_set]
    mounts["placedPieces"] = sum(len(row["placementIndices"]) for row in mounts["instances"])
    documents = {SOURCE: scene, ASSEMBLY: assembly, ATTACHMENTS: mounts}
    if registry_changed:
        documents[REGISTRY] = registry
    changes = {name: (json.dumps(value, ensure_ascii=True, separators=(",", ":"), allow_nan=False) + "\n").encode()
               for name, value in documents.items()}
    changes[PLACEMENTS] = appended_placements(raw, len(placed), len(strings), parts, new_strings)
    return changes, report
