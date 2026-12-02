"""Join original stationary scenery actors to exact installed Classic mesh owners."""

from collections import Counter
import json
import math
from pathlib import Path
import struct

from build57_attachments import read_tlsp
from import_local_kuid98 import folder_key, scalar
from stage_highland_scene_preparation98 import digest, read


STATIC_TAGS = {"JBOm", "sbom"}
ASSEMBLY = "scenery_assembly.json"
SOURCE = "source_scenery.json"
PLACEMENTS = "scenery.bin"


def installed_assembly(assets):
    manifest = assets / "manifest.json"
    if not manifest.is_file() or "catalog" not in (document := read(manifest)):
        return None
    catalogue = (assets / document["catalog"]).resolve()
    stock = catalogue.parent.parent
    member = f"maps/new-route/{ASSEMBLY}"
    descriptor = stock / "maps/new-route/surveyor-content.json"
    stock_assembly = stock / member
    if not descriptor.is_file() or not stock_assembly.is_file():
        return None
    expected, = (row["sha256"] for row in read(descriptor)["files"] if row["path"] == member)
    if digest(stock_assembly) != expected:
        raise ValueError("Installed static scenery assembly differs from the stock descriptor")
    meshes = catalogue.parent / read(catalogue)["meshes"]
    with meshes.open("rb") as stream:
        signature, version, count = struct.unpack("<4sII", stream.read(12))
    if signature != b"TLCM" or version != 1:
        raise ValueError("Unknown installed mesh catalogue geometry format")
    return read(stock_assembly)["assets"], count, expected, digest(meshes)


def asset_key(asset):
    folder = asset["directory"].replace("\\", "/").split("/")[-1]
    return folder_key(folder)


def stock_model(asset, config, origin, mesh_count):
    directory = asset["directory"].replace("\\", "/")
    archive = asset["archive"].replace("\\", "/")
    origin = str(origin).replace("\\", "/")
    if not ("/" + origin.casefold()).endswith(f"/{archive}/{directory}".casefold()):
        return "config provider differs from the exact installed mesh owner"
    if (scalar(config, "kind") != "scenery" or
            any(field in config for field in ("script", "class", "trackside", "animation", "animations")) or
            "speedtree" in json.dumps(config).casefold()):
        return "asset requires another scenery class"
    rows = asset["meshes"]
    model = scalar(config, "asset-filename")
    mode = scalar(config, "nightmode", "none")
    if (not isinstance(model, str) or "mesh-table" in config or
            asset.get("meshTable") or asset.get("onDemand") or asset.get("attachmentEntries") or
            mode not in ("none", "home", "lamp") or mode != asset.get("nightMode") or
            not rows or any(row.get("parent") is not None or not 0 <= row["meshId"] < mesh_count for row in rows)):
        return "asset needs an unreviewed mesh table, animation or attachment"
    day = [row["file"].casefold() for row in rows if not row.get("nightMesh")]
    night = [row["file"].casefold() for row in rows if row.get("nightMesh")]
    if set(day) != {model.casefold() + ".im"} or bool(night) != (mode != "none"):
        return "installed day/night mesh roles differ from the Classic config"
    if any(not name.endswith(".im") for name in night):
        return "unreviewed night mesh format"
    return None


def appended_placements(raw, placed_count, string_count, rows, strings):
    # The existing records and string bytes can be copied directly, preserving
    # even noncanonical float encodings in records the helper does not own.
    first_string = 12 + 28 * placed_count
    data = bytearray(raw[:8] + struct.pack("<I", placed_count + len(rows)))
    data.extend(raw[12:first_string])
    for mesh, position, yaw, name in rows:
        data.extend(struct.pack("<I5fI", mesh, *position, yaw, 1.0, name))
    data.extend(struct.pack("<I", string_count + len(strings)))
    data.extend(raw[first_string + 4:])
    for name in strings:
        encoded = name.encode("utf-8")
        data.extend(struct.pack("<I", len(encoded)))
        data.extend(encoded)
    return bytes(data)


def prepare_static_scene(assets, directory, actors, config_paths, resolve_configs):
    """Return replacement bytes and a coverage receipt for supported missing draws."""
    if not (directory / SOURCE).is_file():
        return {}, {"pending": "source scenery ledger is absent"}
    source = read(directory / SOURCE)
    placement_path, assembly_path = directory / PLACEMENTS, directory / ASSEMBLY
    if (not placement_path.is_file() or not assembly_path.is_file()) and any(
            row["placementIndices"] for row in source["records"]):
        return {}, {"pending": "scene projection is absent but the source ledger names existing placements"}
    raw = placement_path.read_bytes() if placement_path.is_file() else struct.pack("<4sIII", b"TLSP", 2, 0, 0)
    placed, strings = read_tlsp(raw)
    if placed and not assembly_path.is_file():
        return {}, {"pending": "existing scene placement bank has no assembly"}
    assembly = read(assembly_path) if assembly_path.is_file() else {"assets": {}, "instances": []}
    donor = installed_assembly(assets)
    if donor is None:
        return {}, {"pending": "the installed stock catalogue has no pinned scenery assembly"}
    stock, mesh_count, assembly_pin, mesh_pin = donor
    actor_by_id = {row["recordId"]: row for row in actors}
    if len(actor_by_id) != len(actors):
        raise ValueError("Repeated source actor ID")
    eligible, missing = [], Counter()
    for row in source["records"]:
        if row["placementIndices"] or row["tag"] not in STATIC_TAGS:
            continue
        actor = actor_by_id.get(row["recordId"])
        if actor is None:
            raise ValueError("Scenery ledger contains an unknown Classic static actor")
        wire = actor["kuid"]
        base = wire.rsplit(":", 1)[0]
        if (row["recordOffset"] != actor["recordOffset"] or row["tag"] != actor["tag"] or
                row["kuid"] not in (wire, base) or row.get("sourceKuid", wire) != wire or
                tuple(row.get("sourcePoseWords", actor["sourcePoseWords"])) != tuple(actor["sourcePoseWords"])):
            raise ValueError(f"Static scenery ledger differs from original actor {actor['recordId']}")
        key = tuple(map(int, wire.split(":")))
        asset = stock.get(base)
        if asset is None or asset_key(asset) != key:
            missing[(wire, "no exact installed mesh owner")] += 1
            continue
        if actor.get("coordinate") is not None:
            raise ValueError(f"Stationary scenery has a track attachment: {actor['recordId']}")
        yaw, pitch, roll = struct.unpack("<3f", struct.pack("<3I", *actor["sourcePoseWords"][4:7]))
        if pitch != 0 or roll != 0 or not all(map(math.isfinite, (*actor["position"], yaw))):
            missing[(wire, "pose requires more than the stock yaw transform")] += 1
            continue
        eligible.append((actor, row, key, base, asset, yaw))
    wanted = {row[2] for row in eligible}
    exact_configs, config_sources, errors = resolve_configs(config_paths, wanted) if wanted else ({}, {}, [])
    named = {name: index for index, name in enumerate(strings)}
    new_strings, added = [], []
    owners = {}
    for actor, row, key, base, asset, yaw in eligible:
        if key not in exact_configs:
            missing[(actor["kuid"], "exact Classic config unavailable")] += 1
            continue
        config, origin = exact_configs[key]
        reason = stock_model(asset, config, origin, mesh_count)
        existing = assembly["assets"].get(base)
        if reason is not None or (existing is not None and existing != asset):
            missing[(actor["kuid"], reason or "map already has a different mesh assembly")] += 1
            continue
        name = asset["name"]
        if name not in named:
            named[name] = len(strings) + len(new_strings)
            new_strings.append(name)
        first = len(placed) + len(added)
        added.extend((part["meshId"], actor["position"], yaw, named[name]) for part in asset["meshes"])
        row["placementIndices"] = list(range(first, len(placed) + len(added)))
        assembly["assets"][base] = asset
        owners[actor["kuid"]] = dict(origin=str(origin), meshIds=[part["meshId"] for part in asset["meshes"]],
                                     nightMode=asset["nightMode"])
    receipt = dict(installedAssemblySha256=assembly_pin, installedMeshesSha256=mesh_pin,
                   admittedActors=sum(bool(row[1]["placementIndices"]) for row in eligible),
                   addedParts=len(added), owners=owners, configSources=config_sources, configErrors=errors[:20],
                   unresolved=[dict(kuid=kuid, reason=reason, actors=count)
                               for (kuid, reason), count in sorted(missing.items())])
    if not added:
        return {}, receipt
    changes = {name: (json.dumps(value, ensure_ascii=True, separators=(",", ":"), allow_nan=False) + "\n").encode()
               for name, value in ((SOURCE, source), (ASSEMBLY, assembly))}
    changes[PLACEMENTS] = appended_placements(raw, len(placed), len(strings), added, new_strings)
    return changes, receipt
