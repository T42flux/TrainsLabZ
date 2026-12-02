"""Build ordinary scene placement and trackside banks for the exact older Highland OBS."""

import argparse
from collections import Counter, defaultdict
import hashlib
import json
import math
from pathlib import Path
import struct
from tempfile import TemporaryDirectory

import numpy as np

from import_local_kuid98 import checked_key, folder_key, label
from normalize_local_route_obs98 import HEADER9, TRAILER9, packed_kuid
from prepare_legacy_highland_ground_r62298 import KUID, MAP, TRACK_SHA
from prepare_northbay_trackside_scripts98 import rail_index
from stage_highland_scene_preparation98 import digest, link, read, write
from build57_attachments import read_tlsp, sample
from native_attachments import records, track_coordinate, TRACKSIDE_TAGS
from source_semantics62 import _base


OBS_SHA = "68bac08a2ffefd256d4578838122b23c55aafcda0a75a32fd8119b19d2ccfd38"
STOCK = ("usa-city-and-country", "outback-australia", "black-forest", "rosworth-vale-sp2")
DRAW_TAGS = {"sbom", "JBOm", "bOgs", "2Ost", "bOnj"}
ATTACHED = {tag.decode("ascii") for tag in TRACKSIDE_TAGS}


def compact(path, value):
    with path.open("x", encoding="utf-8", newline="\n") as target:
        json.dump(value, target, ensure_ascii=True, separators=(",", ":"), allow_nan=False)
        target.write("\n")


def model_sources(stock, *, folders=STOCK, wanted=None, include_assembly=False, resolve_signal_offsets=False):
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


def actor_rows(raw):
    if not raw.startswith(HEADER9) or not raw.endswith(TRAILER9):
        raise ValueError("Expected full original older Highland OBS9")
    ids = set()
    for p, tag, end in records(raw):
        identity, = struct.unpack_from("<I", raw, p - 4)
        if identity in ids:
            raise ValueError(f"Duplicate original actor {identity}")
        ids.add(identity)
        content, packed = struct.unpack_from("<II", raw, p + 4)
        body = raw[p + 16:end]
        if tag == b"sbom":
            if len(body) != 41 or body[0] != 1 or body[30] != 1:
                raise ValueError(f"Unknown compact actor {identity}")
            at, tail, name = 0, len(body), ""
        else:
            common, tail = _base(body)
            at = 9 + (16 + struct.unpack_from("<I", body, 21)[0] if body[8] else 0)
            name = common["name"]
        pose = struct.unpack_from("<7I", body, at + 1)
        h, v, x, y, z, yaw, pitch, roll = struct.unpack_from("<hh6f", body, at + 1)
        if not all(map(math.isfinite, (x, y, z, yaw, pitch, roll))):
            raise ValueError(f"Nonfinite actor pose {identity}")
        coordinate = track_coordinate(raw, {"tracksideOffset": p + 16 + tail}, end) if tag in TRACKSIDE_TAGS else None
        camera = None
        if tag == b"bOmc":
            version, *target, mode = struct.unpack_from("<6I", body, tail)
            if version != 0 or mode not in (0, 1) or tail + 24 != len(body):
                raise ValueError(f"Unknown original camera record {identity}")
            camera = [identity, mode, list(pose[:4]), target]
        yield dict(recordId=identity, recordOffset=p, tag=tag.decode("ascii"),
                   kuid=packed_kuid(content, packed), keyBits=[content, packed], name=name,
                   sourcePoseWords=pose, sourceBodySha256=hashlib.sha256(body).hexdigest(),
                   position=(h * 720.0 + x, z, -(v * 720.0 + y)), yaw=math.degrees(yaw),
                   canUseYawOnly=pitch == 0, coordinate=coordinate, camera=camera)
    if len(ids) != 20309:
        raise ValueError("Original OBS9 actor population changed")


def fitted_mount(row, model, vertices, links, paths):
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


def write_tlsp(path, placed, strings):
    with path.open("xb") as output:
        output.write(struct.pack("<4sII", b"TLSP", 2, len(placed)))
        for mesh, position, yaw, name in placed:
            output.write(struct.pack("<I5fI", mesh, *position, yaw, 1.0, name))
        output.write(struct.pack("<I", len(strings)))
        for name in strings:
            data = name.encode("utf-8")
            output.write(struct.pack("<I", len(data)) + data)


def prepare(preview, stock, output):
    if output.exists():
        raise FileExistsError("Choose a fresh private actor preview")
    prior = read(preview / "receipt.json")
    assets = preview / "TrainzResources"
    relative = Path("maps") / MAP
    original = assets / relative
    manifest = read(original / "manifest.json")
    stock_catalog = (stock / "catalog/manifest.json").resolve()
    if (prior["privateOnly"] is not True or prior["mapKuid"] != KUID or
            manifest["routePreparationOnly98"] is not True or
            Path(read(assets / "manifest.json")["catalog"]).resolve() != stock_catalog or
            digest(original / "authored_route.trk") != TRACK_SHA or
            digest(original / "native-source/route/mapfile.obs") != OBS_SHA):
        raise ValueError("Expected the pinned older Highland private route and installed catalogue")
    models, scripts, input_hashes = model_sources(stock)
    input_hashes["catalog/manifest.json"] = digest(stock_catalog)
    input_hashes["catalog/meshes.bin"] = digest(stock_catalog.parent / "meshes.bin")
    raw = (original / "native-source/route/mapfile.obs").read_bytes()
    links = {row["handle"]: row for row in read(original / "link_handles.json")["links"]}
    geometry = read(original / "curve_geometry.json")["paths"]
    knots, nonrail = rail_index(original, expected=(71, 5), excluded_kinds={"road", "other"})
    tracks = (original / "track.bin").read_bytes()
    vertices = np.frombuffer(tracks, dtype="<f4", count=3 * struct.unpack_from("<I", tracks, 8)[0], offset=12).reshape(-1, 3)
    placed, rows, attachments, registry, names, cameras = [], [], [], [], [], []
    strings, selected, omitted = {}, {}, Counter()
    for row in actor_rows(raw):
        actor, wire, tag, name = (row[k] for k in ("recordId", "kuid", "tag", "name"))
        key = wire.rsplit(":", 1)[0]
        names_row = [actor, tag, *row["keyBits"], name]
        coord = row["coordinate"]
        where = row["position"]
        yaw = row["yaw"]
        model = models.get((wire, tag))
        if coord:
            if coord["handle"] not in links or not math.isfinite(coord["distance"]) or coord["distance"] < 0:
                raise ValueError(f"Original attachment {actor} has no valid host")
            bits, = struct.unpack("<I", struct.pack("<f", coord["distance"]))
            names_row.extend((coord["handle"], bits))
            resolved = fitted_mount(row, model, vertices, links, geometry) if model else None
            if resolved is None:
                model = None
            else:
                where, yaw, center = resolved
        if row["camera"]:
            cameras.append(row["camera"])
        names.append(names_row)
        indices = []
        if model and row["canUseYawOnly"]:
            model_name = model["assetName"]
            name_index = strings.setdefault(model_name, len(strings))
            for mesh in model["meshes"]:
                indices.append(len(placed))
                placed.append((mesh, where, yaw, name_index))
            selected[(wire, tag)] = model
        else:
            omitted[(wire, tag)] += 1
        rows.append({key_: row[key_] for key_ in ("recordId", "recordOffset", "tag", "sourcePoseWords", "sourceBodySha256")} |
                    dict(kuid=key, sourceKuid=wire, name=name, placementIndices=indices))
        if not coord:
            continue
        attachment = dict(recordOffset=row["recordOffset"], tag=tag, kuid=key, sourceKuid=wire, name=name,
                          position=row["position"], rotation=yaw, **coord, resolvedHandle=coord["handle"],
                          resolvedDistance=coord["distance"], resolvedForward=coord["forward"],
                          placementIndices=indices, positionSource="saved native host and installed asset offset"
                          if indices else "original attachment retained without drawable model")
        if indices:
            attachment.update(assetName=model_name, trackside=model["trackside"], center=center,
                              resolvedPosition=where, yaw=yaw)
            definitions = scripts.get(key, [])
            signatures = {(entry["kind"], entry["class"], entry["asset"]["asset_kind"]) for entry in definitions}
            if tag != "bOnj" and len(signatures) == 1:
                registry.append({**definitions[0], "id": f"native:route:{actor}", "native_source_member": "route/mapfile.obs",
                                 "native_source_id": actor, "world_pos": where, "yaw": yaw,
                                 "host": dict(source_handle=coord["handle"], source_distance=coord["distance"],
                                              facing=1 if coord["forward"] else -1)})
        attachments.append(attachment)

    with TemporaryDirectory(dir=output.parent, prefix=".highland-scene-actors-") as scratch:
        stage = Path(scratch) / "scene"
        target = stage / "TrainzResources" / relative
        replaced = {str((relative / name).as_posix()) for name in ("scenery.bin", "manifest.json", "import_coverage.json")}
        for name, expected in prior["members"].items():
            if name not in replaced:
                link(assets / name, stage / "TrainzResources" / name, expected)
        write_tlsp(target / "scenery.bin", placed, strings)
        compact(target / "source_scenery.json", dict(schema="source-scenery/1", records=rows, extractionSkipped=[]))
        compact(target / "source_attachments.json", dict(schema="native-source-attachments/1", instances=attachments,
                unresolved=[{"recordOffset": row["recordOffset"], "handle": row["handle"]}
                            for row in attachments if not row["placementIndices"]],
                placedPieces=sum(len(row["placementIndices"]) for row in attachments), nullRecords=0))
        compact(target / "external-map-names.json", dict(schema="trainzlab-external-map-names/1", routeKuid=KUID,
                trackSha256=TRACK_SHA, sourceObsSha256=OBS_SHA, actors=names, cameras=cameras))
        compact(target / "trackside_scripts.json", dict(schema="gsl-trackside-scripts/v1",
                track_sha256=digest(original / "track.bin"), objects=[*knots, *registry]))
        manifest["externalMapNames98"] = {"manifestSha256": digest(target / "external-map-names.json")}
        write(target / "manifest.json", manifest)
        coverage = read(original / "import_coverage.json")
        coverage["omittedOwners"] = ["unresolved OBS mesh owners and executable compound state",
                                     "Daylight vehicles", "typed player session"]
        write(target / "import_coverage.json", coverage)
        files = {path.relative_to(stage / "TrainzResources").as_posix(): digest(path)
                 for path in sorted((stage / "TrainzResources").rglob("*")) if path.is_file()}
        counts = Counter(row["tag"] for row in rows if row["placementIndices"])
        write(stage / "receipt.json", {**prior, "sourceObsSha256": OBS_SHA, "members": files,
                  "omittedOwners": coverage["omittedOwners"], "drawableActorCounts": counts,
                  "parts": len(placed), "cameraOwners": len(cameras), "sourceAttachments": len(attachments),
                  "tracksideRegistry": len(registry), "railJunctions": len(knots), "nonrailBranchKnots": nonrail,
                  "installedInputs": input_hashes,
                  "models": {f"{key}/{tag}": model for (key, tag), model in sorted(selected.items())},
                  "omittedByExactKuidAndClass": {f"{key}/{tag}": count for (key, tag), count in sorted(omitted.items())}})
        stage.rename(output)
    print(f"Prepared {sum(counts.values())} exact model owners and {len(placed)} placed parts, {len(registry)} trackside rows.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("preview", "stock", "output"):
        parser.add_argument(name, type=Path)
    args = parser.parse_args()
    prepare(args.preview.absolute(), args.stock.absolute(), args.output.absolute())
