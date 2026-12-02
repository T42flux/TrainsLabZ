"""Join original stationary scenery actors to exact installed Classic mesh owners."""

from collections import Counter
from hashlib import sha256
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
ATTACHMENTS = "source_attachments.json"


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


def same_provider(asset, origin):
    directory = asset["directory"].replace("\\", "/")
    archive = asset["archive"].replace("\\", "/")
    origin = str(origin).replace("\\", "/")
    return ("/" + origin.casefold()).endswith(f"/{archive}/{directory}".casefold())


def stock_model(asset, config, origin, mesh_count):
    if not same_provider(asset, origin):
        return "config provider differs from the exact installed mesh owner"
    if (scalar(config, "kind") != "scenery" or
            any(field in config for field in ("script", "class", "trackside", "animation", "animations")) or
            "speedtree" in json.dumps(config).casefold()):
        return "asset requires another scenery class"
    rows = asset["meshes"]
    model = scalar(config, "asset-filename")
    mode = scalar(config, "nightmode", "none")
    table = config.get("mesh-table")
    expected = ({slot["mesh"].casefold() for slot in table.values() if isinstance(slot, dict) and "mesh" in slot}
                if isinstance(table, dict) else {model.casefold() + ".im"} if isinstance(model, str) else set())
    if (bool(table) != bool(asset.get("meshTable")) or asset.get("onDemand") or asset.get("attachmentEntries") or
            mode not in ("none", "home", "lamp") or mode != asset.get("nightMode") or
            not rows or any(row.get("parent") is not None and not row.get("frames") or
                            not 0 <= row["meshId"] < mesh_count for row in rows)):
        return "asset needs an unreviewed mesh table, animation or attachment"
    day = [row["file"].casefold() for row in rows if not row.get("nightMesh")]
    night = [row["file"].casefold() for row in rows if row.get("nightMesh")]
    if set(day) != expected or bool(night) != (mode != "none") or not expected:
        return "installed day/night mesh roles differ from the Classic config"
    if any(not name.endswith(".im") for name in night):
        return "unreviewed night mesh format"
    for row in rows:
        if not (frames := row.get("frames")):
            continue
        fps = row.get("fps")
        if (not isinstance(fps, (int, float)) or not math.isfinite(fps) or fps < 0 or
                type(row.get("loop")) is not bool or row["loop"] and fps <= 0 or
                any(len(frame) != 12 or not all(map(math.isfinite, frame)) for frame in frames)):
            return "installed animation has an invalid frame or timing"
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


def shift_placement_indices(row, prefix, count):
    indices = row["placementIndices"]
    shifted = [index + count if index >= prefix else index for index in indices]
    row["placementIndices"] = shifted
    return shifted != indices


def authored_terrain(directory):
    descriptor = directory / "authored_terrain.json"
    if not descriptor.is_file():
        return {}
    metadata = read(descriptor)
    ground = directory / "native-source/route/mapfile.gnd"
    track = directory / "authored_route.trk"
    if not ground.is_file() or not track.is_file():
        return {}
    raw = (directory / "authored_terrain.bin").read_bytes()
    boards = metadata["boards"]
    stride = 4 + 76 * 76 * 4
    if (metadata["version"] != 1 or metadata["file"] != "authored_terrain.bin" or
            metadata["sha256"] != sha256(raw).hexdigest() or not 0 < boards <= 4096 or
            len(raw) != 76 + boards * stride or raw[:8] != b"NTH1\x01\0\0\0" or
            struct.unpack_from("<I", raw, 72)[0] != boards or
            raw[8:40].hex() != metadata["sourceSha256"] or metadata["sourceSha256"] != digest(ground) or
            raw[40:72].hex() != metadata["routeSha256"] or metadata["routeSha256"] != digest(track)):
        raise ValueError("Authored terrain differs from the original Classic scenery ground/track binding")
    tiles = {struct.unpack_from("<hh", raw, at): raw[at + 4:at + stride] for at in range(76, len(raw), stride)}
    if len(tiles) != boards:
        raise ValueError("Repeated Classic source terrain sector")
    return tiles


def binary32(value):
    return struct.unpack("<f", struct.pack("<f", value))[0]


def elevated_scenery_position(words, tiles):
    # Original native sector normalization and the 76-square padded sampler.
    h, v, east, north, _, _, _, offset = struct.unpack("<hh6f", struct.pack("<7I", *words))

    def normalize(board, local):
        shift = int(binary32(binary32(0.0001) + binary32(local * binary32(1 / 720)))) - int(local < 0)
        shift = (shift + 32768) % 65536 - 32768
        return (board + shift + 32768) % 65536 - 32768, binary32(local - shift * 720)

    h, east = normalize(h, east)
    v, north = normalize(v, north)
    tile = tiles.get((h, v))
    if tile is None:
        return None
    u, w = binary32(east / 10), binary32(north / 10)
    x, y = int(u), int(w)
    if not (-2 <= x <= 72 and -2 <= y <= 72):
        return None
    i = (y + 2) * 76 + x + 2
    du, dw = binary32(u - x), binary32(w - y)
    a, a_next = struct.unpack_from("<2f", tile, i * 4)
    b, b_next = struct.unpack_from("<2f", tile, (i + 76) * 4)
    left = binary32(a + binary32(binary32(a_next - a) * du))
    right = binary32(b + binary32(binary32(b_next - b) * du))
    ground = binary32(left + binary32(binary32(right - left) * dw))
    if not math.isfinite(ground):
        raise ValueError("Nonfinite Classic scenery terrain height")
    return binary32(h * 720 + east), binary32(ground + offset), -binary32(v * 720 + north)


def prepare_static_scene(assets, directory, actors, config_paths, resolve_configs, scene_changes=None):
    """Return replacement bytes and a coverage receipt for supported missing draws."""
    scene_changes = scene_changes or {}

    def has(name):
        return name in scene_changes or (directory / name).is_file()

    def data(name):
        return scene_changes[name] if name in scene_changes else (directory / name).read_bytes()

    if not has(SOURCE):
        return {}, {"pending": "source scenery ledger is absent"}
    source = json.loads(data(SOURCE))
    if (not has(PLACEMENTS) or not has(ASSEMBLY)) and any(
            row["placementIndices"] for row in source["records"]):
        return {}, {"pending": "scene projection is absent but the source ledger names existing placements"}
    raw = data(PLACEMENTS) if has(PLACEMENTS) else struct.pack("<4sIII", b"TLSP", 2, 0, 0)
    placed, strings = read_tlsp(raw)
    if placed and not has(ASSEMBLY):
        return {}, {"pending": "existing scene placement bank has no assembly"}
    assembly = (json.loads(data(ASSEMBLY)) if has(ASSEMBLY) else
                dict(schema="source-scenery-assembly/1", assets={}, instances=[], unresolved=[]))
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
        yaw, pitch, elevation = struct.unpack("<3f", struct.pack("<3I", *actor["sourcePoseWords"][4:7]))
        if pitch != 0 or not all(map(math.isfinite, (*actor["position"], yaw, elevation))):
            missing[(wire, "pose requires more than the stock yaw transform")] += 1
            continue
        eligible.append((actor, row, key, base, asset, yaw, elevation))
    wanted = {row[2] for row in eligible}
    providers = {row[2]: row[4] for row in eligible}
    exact_configs, config_sources, errors = (resolve_configs(config_paths, wanted,
        accept=lambda key, origin: same_provider(providers[key], origin)) if wanted else ({}, {}, []))
    named = {name: index for index, name in enumerate(strings)}
    new_strings, added = [], []
    owners = {}
    added_actors = set()
    new_animations = []
    terrain = None
    for actor, row, key, base, asset, yaw, elevation in eligible:
        if key not in exact_configs:
            missing[(actor["kuid"], "exact Classic config unavailable")] += 1
            continue
        config, origin = exact_configs[key]
        reason = stock_model(asset, config, origin, mesh_count)
        existing = assembly["assets"].get(base)
        if reason is not None or (existing is not None and existing != asset):
            missing[(actor["kuid"], reason or "map already has a different mesh assembly")] += 1
            continue
        position = actor["position"]
        if elevation != 0:
            if terrain is None:
                terrain = authored_terrain(directory)
            position = elevated_scenery_position(actor["sourcePoseWords"], terrain)
            if position is None:
                missing[(actor["kuid"], "source ground unavailable for the saved elevation offset")] += 1
                continue
        name = asset["name"]
        if name not in named:
            named[name] = len(strings) + len(new_strings)
            new_strings.append(name)
        first = len(placed) + len(added)
        added.extend((part["meshId"], position, math.degrees(yaw), named[name]) for part in asset["meshes"])
        for index, part in enumerate(asset["meshes"], first):
            if frames := part.get("frames"):
                new_animations.append(dict(placementIndex=index, meshId=part["meshId"], kuid=base,
                    frames=frames, fps=part["fps"], loop=part["loop"]))
        row["placementIndices"] = list(range(first, len(placed) + len(added)))
        added_actors.add(actor["recordId"])
        assembly["assets"][base] = asset
        owners[actor["kuid"]] = dict(origin=str(origin), meshIds=[part["meshId"] for part in asset["meshes"]],
                                     nightMode=asset["nightMode"])
    receipt = dict(installedAssemblySha256=assembly_pin, installedMeshesSha256=mesh_pin,
                   admittedActors=sum(bool(row[1]["placementIndices"]) for row in eligible),
                   addedParts=len(added), animatedParts=len(new_animations), owners=owners,
                   configSources=config_sources, configErrors=errors[:20],
                   unresolved=[dict(kuid=kuid, reason=reason, actors=count)
                               for (kuid, reason), count in sorted(missing.items())])
    if not added:
        return {}, receipt
    # Portable scene banks are loaded after the TLSP prefix. Their existing
    # owners move with the same insertion in the runtime placement array.
    prefix, count = len(placed), len(added)
    for row in source["records"]:
        if row["recordId"] not in added_actors:
            shift_placement_indices(row, prefix, count)
    for instance in assembly["instances"]:
        if instance["placementIndex"] >= prefix:
            instance["placementIndex"] += count
    assembly["instances"].extend(new_animations)
    documents = {SOURCE: source, ASSEMBLY: assembly}
    if has(ATTACHMENTS):
        attachments = json.loads(data(ATTACHMENTS))
        amended = False
        for row in attachments["instances"]:
            amended |= shift_placement_indices(row, prefix, count)
        if amended:
            documents[ATTACHMENTS] = attachments
    changes = {name: (json.dumps(value, ensure_ascii=True, separators=(",", ":"), allow_nan=False) + "\n").encode()
               for name, value in documents.items()}
    changes[PLACEMENTS] = appended_placements(raw, len(placed), len(strings), added, new_strings)
    return changes, receipt
