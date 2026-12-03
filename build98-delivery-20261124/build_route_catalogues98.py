"""Write an imported Classic route's own catalogue files and its route-catalogues.json declaration.

Works on prepared Classic route folders TrainzResources/maps/<id>/ with original source banks,
prepared scenery and track inputs, and a manifest.json naming their sourceRoute. It derives:

  trackDirection         2Ost Trackside direction rows in the ClassicTrackNavigation98 format
  trackTriggerRanges     Trigger and TrackMark primary windows; adds the Trigger owners to trackside_scripts.json
  junctionTriggerRanges  bOnj junction lever windows
  scene inputs           original actor names, cameras, installed static meshes and speed restrictions

Asset configs come from the same scanner the KUID importer uses (JA archives, CDPs, KUID folders), so the
route's own dependencies can be passed with --configs. Kinds it cannot derive yet are declared "pending"
with the reason, and the engine's load report and RouteCatalogues98.Check list them. Population counts are
recorded in catalogues/build-receipt.json, not assumed. The route's original OBS and TRK are never changed.

The generic steps are lifted from the older Highland scripts (stage_older_highland_navigation98.py,
stage_older_highland_targets98.py, stage_older_highland_junction_windows98.py) without their route
constants and census checks.

  python -B build_route_catalogues98.py --assets <TrainzResources> --map <id> [--configs <JA|CDP|folder> ...]
"""

import argparse
from collections import Counter, defaultdict
from contextlib import ExitStack
from hashlib import sha256
import json
import math
import os
from pathlib import Path
import re
import struct
import sys
from tempfile import TemporaryDirectory

HERE = Path(__file__).resolve().parent
LAB = HERE.parent / "TrainsLabZ"
sys.path[:0] = [str(HERE)] + [str(LAB / relative) for relative in (
    "tools/content", "tools/research/scripts", "artifacts/build92-fix2-20261105")]

from import_local_kuid98 import SOURCE_ERRORS, label, scalar, scan_inputs, scan_ja  # noqa: E402
from native_attachments import TRACKSIDE_TAGS, records, track_coordinate  # noqa: E402
from normalize_local_route_obs98 import packed_kuid  # noqa: E402
from normalize_local_route_track98 import validate_trk  # noqa: E402
from source_semantics62 import _base  # noqa: E402
from classic_trackside_source98 import authored_policy, native_contract, verify_native  # noqa: E402
from classic_map_names98 import HEADER8, build_map_names  # noqa: E402
from classic_road_traffic_route98 import prepare_road_traffic_catalogue  # noqa: E402
from classic_attached_scene98 import prepare_attached_scene  # noqa: E402
from classic_installed_trackside98 import (KIND as INSTALLED_TRACKSIDE, RELATIVE as INSTALLED_TRACKSIDE_BANK,
                                           prepare_installed_trackside, retained_installed_trackside)  # noqa: E402
from classic_obs8_actor_rows98 import (NULL_RESOURCE, merge_obs8_attachments, obs8_actor_rows,
                                      validate_trackside_provider_bindings)  # noqa: E402
from classic_compound_scene98 import prepare_compound_scene  # noqa: E402
from classic_fixed_track_shapes98 import (KIND as FIXED_TRACK_SHAPES, RELATIVE as FIXED_TRACK_BANK,
                                          prepare_fixed_track_shapes)  # noqa: E402
from classic_commodity_scene98 import prepare_commodity_scene  # noqa: E402
from classic_scene_seed98 import seed_classic_scene  # noqa: E402
from classic_signal_admission98 import INPUTS as SIGNAL_INPUTS, add_default_signal_aliases, build_signal_admission  # noqa: E402
from classic_scenery_sounds98 import build_scenery_sounds, load_sound_providers  # noqa: E402
from classic_trackmark_owners98 import load_pinned_trackmark_ranges, match_legacy_trackmark_owners  # noqa: E402
from prepare_classic_scene_models98 import prepare_static_scene  # noqa: E402

SCHEMA = "trainzlab-route-catalogues/1"
CLASSIC_TRACKSIDE = "classic-2ost/1"
WORLD_ENVIRONMENT = "worldEnvironment"
WORLD_ENVIRONMENT_SCHEMA = "trainzlab-route-world-environment/1"
WORLD_ENVIRONMENT_FILE = "catalogues/world-environment.json"
MOBILE = Path.home() / "Downloads/Trainz mobile/files (main trainz assets)/TrainzResources"
# Same order as the older Highland scripts: Base.ja, then mobile-1.ja; other builtin archives after.
DEFAULT_CONFIGS = [MOBILE / name for name in ("Base.ja", "builtin/mobile-1.ja", "builtin/mobile-2.ja",
                                              "builtin/mobile-3.ja", "builtin/android-1.ja", "builtin/android-2.ja")]
ELF = LAB / "research/references/apk-libs/libtrainz_ang1gs.so"
LEDGER = ("source_attachments.json", "source_scenery.json", "external-map-names.json",
          "trackside_scripts.json", "speedboards.json")
INPUTS = ("source_attachments.json", "trackside_scripts.json", "authored_route.trk")
ALL_KINDS = ("trackDirection", "trackTriggerRanges", "junctionTriggerRanges", "signalAdmission",
             "commodityProducts", "industryAttachments", "portalAttachments", "scenerySounds",
             "lighting", "lightingProfiles", "bufferSpeeds", INSTALLED_TRACKSIDE)


def digest(path):
    return sha256(path.read_bytes()).hexdigest()


def compact_bytes(value):
    return (json.dumps(value, ensure_ascii=True, separators=(",", ":"), allow_nan=False) + "\n").encode()


def read(path):
    return json.loads(path.read_bytes())


def same_source_legacy_ranges(assets, obs_sha, track_sha):
    catalogue = read(assets / "manifest.json")["catalog"]
    stock = (assets / catalogue).resolve().parent.parent
    path = stock / "backend/track-trigger-ranges83.json"
    if not path.is_file():
        return []
    matches = []
    for key in read(path)["maps"]:
        directory = stock / "maps" / key
        coverage = directory / "import_coverage.json"
        if (coverage.is_file() and read(coverage).get("sourceHashes", {}).get("mapfile.obs") == obs_sha and
                (directory / "authored_route.trk").is_file() and digest(directory / "authored_route.trk") == track_sha):
            matches.append((key, directory))
    if len(matches) > 1:
        raise ValueError("More than one stock trigger catalogue names this original OBS and TRK")
    return load_pinned_trackmark_ranges(path, *matches[0]) if matches else []


def word(value):
    return struct.unpack("<I", struct.pack("<f", value))[0]


def actor_rows(raw):
    """Every OBS actor with its pose and, for track-attached tags, its saved track coordinate."""
    if raw.startswith(HEADER8):
        yield from obs8_actor_rows(raw)
        return
    seen = set()
    for offset, tag, end in records(raw):
        identity, = struct.unpack_from("<I", raw, offset - 4)
        if identity in seen:
            raise ValueError(f"Duplicate original actor {identity}")
        seen.add(identity)
        content, packed = struct.unpack_from("<II", raw, offset + 4)
        body = raw[offset + 16:end]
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
            raise ValueError(f"Nonfinite original actor pose {identity}")
        coordinate = (track_coordinate(raw, {"tracksideOffset": offset + 16 + tail}, end)
                      if tag in TRACKSIDE_TAGS else None)
        yield dict(recordId=identity, recordOffset=offset, tag=tag.decode("ascii"),
                   kuid=packed_kuid(content, packed), name=name, sourcePoseWords=pose,
                   sourceBodySha256=sha256(body).hexdigest(),
                   subclassOffset=offset + 16 + tail,
                   position=(h * 720.0 + x, z, -(v * 720.0 + y)), yaw=math.degrees(yaw),
                   canUseYawOnly=pitch == 0, coordinate=coordinate)


def classify(config):
    """Navigation role of a 2Ost Trackside config, or None when the Classic reader has no rule for it."""
    kind, script_class = scalar(config, "kind"), scalar(config, "class")
    if kind == "scenery" and script_class in ("TrackMark", "Trigger"):
        role = script_class.lower()
    elif script_class is None and kind in ("scenery", "mospeedboard"):
        role = {"mospeedboard": "speedboard" if "speedlimit" in config else "crossingBoard"}.get(kind, "decoration")
    else:
        return None
    saved, limit = authored_policy(config)
    fields = dict(kind=kind)
    if scalar(config, "script") is not None:
        fields["script"] = scalar(config, "script")
    if script_class is not None:
        fields["class"] = script_class
    if "speedlimit" in config:
        fields["speedlimit"] = config["speedlimit"]
    if saved is not None:
        fields["search-limit"] = saved
    return dict(config=fields, navigationRole=role, authoredSearchLimitWord=saved, searchLimit=limit,
                initializedSearchLimitMask=0x08000000 if limit else 0)


def resolve_configs(paths, wanted, *, accept=None, source_bytes=None, config_pins=None):
    """Exact configs for the wanted KUIDs from JA archives, CDPs and KUID folders."""
    found, sources, errors = {}, {}, []
    with ExitStack() as scope:
        for path in paths:
            if not path.exists():
                continue
            rows = (scan_ja(path, scope, requested=wanted - found.keys(), errors=errors)
                    if path.suffix.lower() == ".ja" else scan_inputs([path], scope, errors))
            for source in rows:
                if source.key not in wanted or (accept is not None and not accept(source.key, source.origin)):
                    continue
                if config_pins and source.key in config_pins and sha256(source.config_bytes).hexdigest() != config_pins[source.key]:
                    continue
                if source.key in found:
                    raise ValueError(f"More than one config for {label(source.key)}: {found[source.key][1]}, {source.origin}")
                found[source.key] = (source.config, source.origin)
                sources.setdefault(str(path), digest(path) if path.is_file() else "folder")
                if source_bytes is not None:
                    raw = source.config_bytes
                    proof = dict(sourceKuid=label(source.key), archive=path.name, entry=source.config_member,
                                 sha256=sha256(raw).hexdigest(), bytes=len(raw), archiveSha256=sources[str(path)])
                    if source.config_crc is not None:
                        proof.update(crc=source.config_crc, crcVerified=True)
                    source_bytes[source.key] = (raw, proof)
            if found.keys() >= wanted:
                break
    return found, sources, errors


def restriction_bank(mounts, by_offset, configs, classified, obs_sha, track_sha, attachment_sha, route_kuid):
    objects = []
    for mount in mounts:
        actor = by_offset[mount["recordOffset"]]
        wire = actor["kuid"]
        if wire == NULL_RESOURCE:
            continue
        policy = classified[wire]
        config, _ = configs[tuple(map(int, policy["approvedKuid"].split(":")))]
        role = policy["navigationRole"]
        speed = scalar(config, "speedlimit")
        if role == "speedboard":
            if isinstance(speed, bool) or not isinstance(speed, (int, float)) or not math.isfinite(speed) or speed <= 0:
                return None, f"{wire} has no positive original speedlimit"
            # The engine loads the original limit into a binary32 field.
            speed = struct.unpack("<f", struct.pack("<f", speed))[0]
        elif speed is not None:
            return None, f"{wire} has a limit on an unreviewed {role} config"
        rotation = struct.unpack("<f", struct.pack("<I", actor["sourcePoseWords"][4]))[0]
        offset = actor["recordOffset"]
        objects.append(dict(id=f"speedboard:{offset}", kind="trackside" if role in ("decoration", "crossingBoard") else role,
                            asset=dict(kuid=mount["kuid"], username=policy["username"]), recordOffset=offset,
                            host=actor["coordinate"]["handle"], position=actor["position"], rotation=rotation,
                            speedLimitKmh=None if speed is None else 3.6 * speed, speedMps=speed))
    return dict(schema="authored-speedboards/1", routeKuid=route_kuid,
                source=dict(attachments=attachment_sha, originalObsSha256=obs_sha, originalTrackSha256=track_sha),
                objects=objects), None


def signal_providers(actors, mounts, choices, config_paths):
    wires = {row["kuid"] for row in actors if row["tag"] == "bOgs" and row["kuid"] != NULL_RESOURCE}
    approved = {wire: tuple(int(x) for x in choices.get(wire, wire).split(":")) for wire in wires}
    mounted = defaultdict(set)
    pinned = defaultdict(set)
    for row in mounts:
        if row["tag"] != "bOgs" or "resolvedAsset" not in row or row.get("sourceKuid") not in wires:
            continue
        asset = row["resolvedAsset"]
        if not {"user", "content", "version"} <= asset.keys():
            continue
        key = tuple(asset[k] for k in ("user", "content", "version"))
        wire = row["sourceKuid"]
        mounted[wire].add(key)
        if asset.get("configSha256"):
            pinned[wire].add(asset["configSha256"])
    for wire, keys in mounted.items():
        if len(keys) != 1 or next(iter(keys))[:2] != approved[wire][:2]:
            raise ValueError(f"More than one installed or foreign MOSignal provider for {wire}")
        selected = next(iter(keys))
        # Loose and JA scanners spell the built-in revision sentinel as 127.
        if selected[0] >= 0 or not wire.endswith(":127"):
            approved[wire] = selected
    pins = {}
    for wire, values in pinned.items():
        if len(values) != 1 or pins.setdefault(approved[wire], next(iter(values))) not in values:
            raise ValueError(f"Conflicting original MOSignal config identities for {wire}")
    data = {}
    configs, archives, errors = resolve_configs(config_paths, set(approved.values()), source_bytes=data, config_pins=pins)
    missing = sorted(wire for wire, key in approved.items() if key not in configs)
    return {wire: (configs[key], data[key]) for wire, key in approved.items() if key in configs}, dict(
        configArchives=archives, unavailable=missing, configErrors=errors[:20])


def authored_buffer_speeds(providers):
    entries = {}
    for wire, ((cfg, origin), (_, proof)) in sorted(providers.items()):
        if "buffer-speed" not in cfg:
            continue
        speed = scalar(cfg, "buffer-speed")
        if (scalar(cfg, "kind") != "mosignal" or type(speed) not in (int, float) or
                not math.isfinite(speed) or speed < 0):
            raise ValueError(f"Unrecognized authored buffer-speed value for {wire}")
        key = wire.rsplit(":", 1)[0]
        data = dict(speedBits=word(speed), wireKuid=wire, approvedKuid=proof["sourceKuid"], source=proof)
        if entries.setdefault(key, data) != data:
            raise ValueError(f"The route uses more than one original buffer-speed provider for {wire}")
    return entries


def build(assets, map_id, config_paths, elf, scene_changes=None, compound_layout=None,
          industry_source=None, product_bindings=None, sound_samples=None, attachment_projections=(),
          installed_trackside_reference=None, industry_candidates=(), fixed_track_sources=()):
    if Path(map_id).name != map_id or map_id in ("", ".", ".."):
        raise ValueError("Expected a single map folder name")
    scene_changes = {} if scene_changes is None else scene_changes
    directory = assets / "maps" / map_id
    obs_path = directory / "native-source/route/mapfile.obs"
    track_path = directory / "authored_route.trk"
    manifest = read(directory / "manifest.json")
    route_kuid = manifest.get("sourceRoute", {}).get("kuid")
    if not route_kuid:
        raise ValueError("The map manifest names no sourceRoute; prepare the route with the legacy importer first")
    raw, track = obs_path.read_bytes(), track_path.read_bytes()
    actors = list(actor_rows(raw))
    by_offset = {row["recordOffset"]: row for row in actors}
    receipt = dict(map=map_id, routeKuid=route_kuid, obsSha256=digest(obs_path), trackSha256=digest(track_path),
                   actors=len(actors), tags=dict(Counter(row["tag"] for row in actors)))
    files, pending, gaps = {}, {}, []

    def effective_bytes(name):
        return scene_changes[name] if name in scene_changes else (directory / name).read_bytes()

    def effective_digest(name):
        return sha256(effective_bytes(name)).hexdigest()

    def effective_read(name):
        return json.loads(effective_bytes(name))

    traffic, supplemental, traffic_gap = prepare_road_traffic_catalogue(directory, map_id, config_paths, resolve_configs)
    if traffic is not None:
        files["roadTraffic"] = ("catalogues/road-traffic.json", traffic, None)
        scene_changes.update(supplemental)
    receipt["roadTraffic"] = traffic or traffic_gap
    if traffic_gap is not None:
        receipt["roadTrafficGap"] = traffic_gap

    seeded, receipt["sceneSeed"] = seed_classic_scene(directory, actors)
    scene_changes.update({name: value if isinstance(value, bytes) else compact_bytes(value)
                          for name, value in seeded.items()})
    if raw.startswith(HEADER8):
        attachments, added = merge_obs8_attachments(effective_read("source_attachments.json"), actors)
        scene_changes["source_attachments.json"] = compact_bytes(attachments)
        receipt["sourceOnlyAttachments"] = added
    static_changes, static_receipt = prepare_static_scene(assets, directory, actors, config_paths, resolve_configs, scene_changes)
    scene_changes.update(static_changes)
    receipt["staticScene"] = static_receipt
    attached_changes, receipt["attachedScene"] = prepare_attached_scene(assets, directory, actors, config_paths,
                                                                        resolve_configs, scene_changes, attachment_projections)
    scene_changes.update(attached_changes)
    compound_changes, receipt["compounds"] = prepare_compound_scene(assets, directory, route_kuid, raw, track,
                                                                    scene_changes, compound_layout)
    scene_changes.update(compound_changes)
    installed = retained_installed_trackside(directory, map_id, effective_bytes)
    if installed is None and installed_trackside_reference is not None:
        installed, changes, receipt["installedTrackside"] = prepare_installed_trackside(
            map_id, effective_bytes, installed_trackside_reference, attachment_projections)
        scene_changes.update(changes)
    if installed is not None:
        files[INSTALLED_TRACKSIDE] = (INSTALLED_TRACKSIDE_BANK, installed, None)
    fixed_changes, fixed_shapes = prepare_fixed_track_shapes(directory, map_id, route_kuid, raw, track,
                                                            fixed_track_sources, effective_bytes)
    if fixed_shapes is not None:
        scene_changes.update(fixed_changes)
        files[FIXED_TRACK_SHAPES] = (FIXED_TRACK_BANK, fixed_shapes, None)
        mounted = set(fixed_shapes["actors"])
        receipt["compounds"]["gaps"] = [gap for gap in receipt["compounds"]["gaps"]
            if gap.get("actor") not in mounted or gap["reason"] != "compiled shape placement unavailable"]
        receipt["fixedTrackShapes"] = dict(actors=len(mounted), parts=fixed_shapes["parts"])
    attachments = effective_read("source_attachments.json")["instances"]
    name_data = build_map_names(raw, track, route_kuid)
    receipt["names"] = dict(actors=len(name_data["actors"]), cameras=len(name_data["cameras"]))

    # trackDirection: every 2Ost Trackside record joined to its mounted attachment and its config role.
    mounts = [row for row in attachments if row["tag"] == "2Ost"]
    trackside = {offset: row for offset, row in by_offset.items() if row["tag"] == "2Ost"}
    if {row["recordOffset"] for row in mounts} != trackside.keys():
        raise ValueError("The 2Ost records and the mounted Trackside attachments differ")
    provider_path = directory / "trackside-provider-bindings.json"
    providers = (validate_trackside_provider_bindings(read(provider_path), route_kuid, raw, track, actors)
                 if provider_path.is_file() else {})
    wires = {row["kuid"] for row in trackside.values()} - {NULL_RESOURCE}
    chosen = {wire: providers.get(wire, wire) for wire in wires}
    wanted = {tuple(int(part) for part in key.split(":")) for key in chosen.values()}
    configs, config_sources, config_errors = resolve_configs(config_paths, wanted)
    receipt.update(configSources=config_sources, configErrors=config_errors[:20])
    missing = sorted(wanted - configs.keys())
    classified, unsupported = {}, {}
    for wire, approved in sorted(chosen.items()):
        key = tuple(map(int, approved.split(":")))
        if key not in configs:
            continue
        cfg, origin = configs[key]
        policy = classify(cfg)
        if policy is None:
            unsupported[wire] = f"kind {scalar(cfg, 'kind')!r} class {scalar(cfg, 'class')!r}"
        else:
            # Same display name rule as the KUID importer's Source.name.
            classified[wire] = dict(policy, username=str(scalar(cfg, "username") or scalar(cfg, "asset-filename") or wire),
                                    origin=origin, configKind=scalar(cfg, "kind"), approvedKuid=approved)
    _, frames = validate_trk(track)
    links = {handle for tag, _, handle in frames if tag in ("tSkt", "rBkt")}
    instances, same_coordinate = [], defaultdict(list)
    if not missing and not unsupported:
        for mount in mounts:
            offset = mount["recordOffset"]
            record = trackside[offset]
            native, wire = record["coordinate"], record["kuid"]
            cfg, actor = classified.get(wire), record["recordId"]
            handle, distance, forward = (native[field] for field in ("handle", "distance", "forward"))
            if (mount["sourceKuid"] != wire or mount["name"] != record["name"] or handle not in links or
                    not math.isfinite(distance) or distance < 0 or
                    any(mount[field] != native[field] for field in ("handle", "distance", "forward", "sourceOffset"))):
                raise ValueError(f"Trackside cannot join its original placement and rail: {actor}")
            coordinate_offset = native["sourceOffset"]
            end = offset + 16 + struct.unpack_from("<I", raw, offset + 12)[0]
            subclass = raw[record["subclassOffset"]:end]
            distance_bits, = struct.unpack_from("<I", raw, coordinate_offset + 8)
            same_coordinate[(wire, handle, distance_bits)].append(dict(actor=actor, forward=forward))
            instances.append(dict(
                actor=actor, key=f"native:route:{actor}", tag=record["tag"], recordOffset=offset,
                wireKuid=wire, approvedKuid=cfg["approvedKuid"] if cfg else None,
                kind=cfg["config"]["kind"] if cfg else None, scriptClass=cfg["config"].get("class") if cfg else None,
                role=cfg["navigationRole"] if cfg else "nullResource", name=record["name"], handle=handle, distanceBits=distance_bits,
                forward=forward, sourcePoseWords=record["sourcePoseWords"], worldPosition=record["position"],
                rawCoordinateOffset=coordinate_offset, primaryWindowWords=native.get("legacyRangeWords"),
                subclassHex=subclass.hex(), subclassSha256=sha256(subclass).hexdigest(),
                specSearchLimitMask=cfg["initializedSearchLimitMask"] if cfg else None))
    else:
        reasons = [f"no config for {label(key)}" for key in missing[:12]] + \
                  [f"{key}: {why}" for key, why in sorted(unsupported.items())[:12]]
        pending["trackDirection"] = "2Ost Trackside needs configs or rules: " + "; ".join(reasons)
        pending["trackTriggerRanges"] = "needs the trackDirection rows"
        gaps.append(pending["trackDirection"])

    # trackTriggerRanges: Trigger and TrackMark primary windows. New Trigger owners join trackside_scripts.json.
    registry = effective_read("trackside_scripts.json")
    selected_signals, receipt["buffers"] = signal_providers(actors, attachments, providers, config_paths)
    signal_sources = {wire: data for wire, (_, data) in selected_signals.items()}
    signal_registry_error = None
    try:
        registry_changed = add_default_signal_aliases(registry, raw, attachments, signal_sources) != 0
    except ValueError as error:
        registry_changed = False
        signal_registry_error = error
    windows = []
    if not trackside:
        receipt["triggers"] = dict(windows=0, byKuid={}, legacyTrackmarkAliases=0, held=[], refused=[])
    if instances:
        existing = {row["id"]: row for row in registry["objects"]}
        by_attachment = {row["recordOffset"]: row for row in attachments}
        names = {row["recordId"]: row for row in effective_read("source_scenery.json")["records"]}
        legacy_rows = (same_source_legacy_ranges(assets, receipt["obsSha256"], receipt["trackSha256"])
                       if any(row["kind"] == "trackmark" and "native_source_id" not in row for row in existing.values()) else [])
        aliases = match_legacy_trackmark_owners(registry, instances, attachments, legacy_rows)
        if aliases:
            name_data["trackmarkAliases"] = [[owner["routeId"], actor] for actor, owner in aliases.items()]
        held, refused = [], []
        for row in instances:
            role = row["role"]
            if role in ("speedboard", "nullResource", "crossingBoard"):
                continue
            actor, offset, coordinate = row["actor"], row["recordOffset"], row["rawCoordinateOffset"]
            source = by_attachment[offset]
            handle, distance_word, forward = row["handle"], row["distanceBits"], row["forward"]
            if (names[actor]["recordOffset"] != offset or raw[offset:offset + 4] != b"2Ost" or
                    struct.unpack_from("<I", raw, offset - 4)[0] != actor or
                    struct.unpack_from("<4I", raw, coordinate) != (0, handle, distance_word, forward) or
                    (source["resolvedHandle"], word(source["resolvedDistance"]), source["resolvedForward"]) !=
                    (handle, distance_word, forward) or source["name"] != row["name"] or
                    source["sourceKuid"] != row["wireKuid"]):
                raise ValueError(f"Map target differs from its original actor or coordinate: {actor}")
            key, kuid, ranges = row["key"], source["kuid"], row["primaryWindowWords"]
            if role == "decoration":
                if ranges is None:
                    held.append(dict(actor=actor, key=key, kuid=kuid, reason="decoration without a primary window"))
                else:
                    refused.append(dict(actor=actor, key=key, kuid=kuid, reason="decoration with a primary window"))
                continue
            if (ranges is None or raw[coordinate - 9] != 1 or
                    list(struct.unpack_from("<2I", raw, coordinate - 8)) != ranges or
                    not all(math.isfinite(x) and x >= 0 for x in struct.unpack_from("<2f", raw, coordinate - 8))):
                refused.append(dict(actor=actor, key=key, kuid=kuid, reason=f"{role} without a valid primary window"))
                continue
            facing = 1 if forward else -1
            host = dict(source_handle=handle, source_distance=source["resolvedDistance"], facing=facing)
            cfg = classified[row["wireKuid"]]
            has_legacy_contact = any(entry["kind"] == role and entry["asset"]["kuid"] == kuid and
                entry["host"].get("source_handle") == handle and entry["host"].get("source_distance") == host["source_distance"]
                for entry in existing.values()) if role == "trackmark" and key not in existing else False
            if role == "trigger" or role == "trackmark" and key not in existing and not has_legacy_contact:
                if key in existing:
                    if existing[key]["kind"] != role or existing[key]["asset"]["kuid"] != kuid or existing[key]["host"] != host:
                        raise ValueError(f"Existing trigger owner differs from its original event owner: {actor}")
                else:
                    if "assetName" in source and source["assetName"] != cfg["username"]:
                        raise ValueError(f"Trigger name differs from its config: {actor}")
                    registry["objects"].append(dict(id=key, kind=role, **{"class": cfg["config"]["class"]},
                        asset=dict(kuid=kuid, username=cfg["username"], asset_kind=cfg["config"]["kind"]),
                        native_source_member="route/mapfile.obs", native_source_id=actor,
                        world_pos=source.get("resolvedPosition", source["position"]),
                        yaw=source.get("yaw", source["rotation"]), host=host))
                    registry_changed = True
            elif owner := aliases.get(actor):
                key, facing = owner["routeId"], owner["facing"]
            else:
                def same_owner(entry):
                    return entry["kind"] == role and entry["asset"]["kuid"] == kuid and all(
                        entry["host"].get(field) == value for field, value in host.items())
                peers = [entry for entry in existing.values() if entry.get("kind") == role and same_owner(entry)]
                if key in existing and same_owner(existing[key]):
                    pass
                elif key not in existing and len(peers) == 1:
                    key = peers[0]["id"]
                else:
                    refused.append(dict(actor=actor, key=key, kuid=kuid, reason="trackmark has no unique matching saved owner"))
                    continue
            windows.append(dict(routeId=key, kuid=kuid, recordOffset=offset, sourceHandle=handle,
                                sourceDistanceBits=distance_word, facing=facing, rangeWords=ranges))
        receipt["triggers"] = dict(windows=len(windows), byKuid=dict(Counter(row["kuid"] for row in windows)),
                                   legacyTrackmarkAliases=len(aliases), held=held, refused=refused)
        if refused:
            gaps.append(f"trackTriggerRanges: {len(refused)} Trigger/TrackMark owner(s) refused")
    if registry_changed:
        scene_changes["trackside_scripts.json"] = compact_bytes(registry)

    scene_changes["external-map-names.json"] = compact_bytes(name_data)
    manifest["sourceRoute"]["config"] = "native-source/route"
    manifest["externalMapNames98"] = dict(manifest.get("externalMapNames98", {}),
        manifestSha256=effective_digest("external-map-names.json"),
        junctionSourceMembers={name: effective_digest(name) for name in ("source_scenery.json", "source_attachments.json")})
    bridge_name = "source_bridge_specs.json"
    if ((directory / "authored_route.json").is_file() and "externalBridgeSpecs98" not in manifest and
            bridge_name not in scene_changes and not (directory / bridge_name).exists() and
            not any(tag == "rBkt" for tag, _, _ in frames)):
        bridge_bank = dict(schema="source-bridge-specs/1", routes={map_id: receipt["trackSha256"]}, specs={})
        scene_changes[bridge_name] = compact_bytes(bridge_bank)
        manifest["externalBridgeSpecs98"] = dict(manifestSha256=effective_digest(bridge_name))
        receipt["bridgeSpecifications"] = dict(count=0, sourceTrackSha256=receipt["trackSha256"])
    scene_changes["manifest.json"] = compact_bytes(manifest)

    if instances or not trackside:
        bank, reason = restriction_bank(mounts, by_offset, configs, classified, receipt["obsSha256"],
                                        receipt["trackSha256"], effective_digest(LEDGER[0]), route_kuid)
        if bank is not None:
            scene_changes["speedboards.json"] = compact_bytes(bank)
            receipt["restrictions"] = dict(Counter(row["kind"] for row in bank["objects"]))
        elif not (directory / "speedboards.json").is_file():
            pending["trackDirection"] = reason
            pending["trackTriggerRanges"] = reason
            gaps.append(reason)
            instances = []

    if instances or not trackside:
        roles = Counter(row["role"] for row in instances)
        ledger = {name: effective_digest(name) for name in LEDGER}
        colocated = [dict(wireKuid=wire, handle=handle, distanceBits=distance, actors=owners)
                     for (wire, handle, distance), owners in sorted(same_coordinate.items()) if len(owners) > 1]
        route = dict(routeKuid=route_kuid, originalObsSha256=receipt["obsSha256"],
                     originalTrackSha256=receipt["trackSha256"], attachmentSha256=ledger[LEDGER[0]], ledger=ledger,
                     records=len(instances), concreteRecords=len(instances) - roles["nullResource"],
                     searchLimitedRecords=sum(bool(x["specSearchLimitMask"]) for x in instances),
                     roles=dict(roles), colocatedCoordinates=colocated, instances=instances)
        assets_out = {item["approvedKuid"]: {k: v for k, v in item.items() if k not in ("origin", "approvedKuid")}
                      for item in classified.values()}
        files["trackDirection"] = ("catalogues/track-direction.json", dict(
            schema="original-track-direction-assets/1",
            nativeContract=verify_native(elf) if elf is not None else native_contract(), maps={map_id: route},
            assets=assets_out, sourceProofs=dict(configSources=config_sources)), CLASSIC_TRACKSIDE)
        receipt["trackDirection"] = dict(records=len(instances), roles=dict(roles),
                                         searchLimited=route["searchLimitedRecords"], colocated=len(colocated),
                                         nativeContractEvidence="replayed ELF" if elf is not None else "retained proof")
        inputs = {name: effective_digest(name) for name in INPUTS}
        if receipt["triggers"]["refused"]:
            pending["trackTriggerRanges"] = "one or more authored targets lack a unique, matching registry owner"
        else:
            files["trackTriggerRanges"] = ("catalogues/track-trigger-ranges.json", dict(
                schema="original-map-track-trigger-ranges/1",
                maps={map_id: dict(inputs=inputs, rows=windows, unadmitted=[])}), None)

    # junctionTriggerRanges: every bOnj lever window joined to its attached route owner.
    wanted_joins = {row["recordOffset"]: row for row in attachments if row["tag"] == "bOnj"}
    junctions, junction_refused, no_primary = [], [], []
    for original in actors:
        if original["tag"] != "bOnj":
            continue
        offset, saved = original["recordOffset"], original["coordinate"]
        kuid = original["kuid"].rsplit(":", 1)[0]
        actual = wanted_joins.pop(offset, None)
        range_words = saved.get("legacyRangeWords")
        if (actual is None or kuid != actual["kuid"] or
                (saved["handle"], word(saved["distance"]), saved["forward"]) !=
                (actual["resolvedHandle"], word(actual["resolvedDistance"]), actual["resolvedForward"])):
            junction_refused.append(dict(recordOffset=offset, kuid=kuid))
            continue
        if range_words is None:
            no_primary.append(offset)
            continue
        if not saved["legacy"] or len(range_words) != 2:
            junction_refused.append(dict(recordOffset=offset, kuid=kuid))
            continue
        junctions.append(dict(kuid=kuid, recordOffset=offset, sourceHandle=saved["handle"],
                              sourceDistanceBits=word(saved["distance"]), forward=saved["forward"], rangeWords=range_words))
    receipt["junctions"] = dict(windows=len(junctions), noPrimary=no_primary, refused=junction_refused, unjoinedAttachments=sorted(wanted_joins),
                                rangeWords={f"{a},{b}": n for (a, b), n in
                                            Counter(tuple(row["rangeWords"]) for row in junctions).items()})
    if junction_refused or wanted_joins:
        gaps.append(f"junctionTriggerRanges: {len(junction_refused)} refused, {len(wanted_joins)} unjoined attachment(s)")
    inputs = {name: effective_digest(name) for name in INPUTS}
    if junction_refused or wanted_joins:
        pending["junctionTriggerRanges"] = "one or more original junction ranges could not be joined"
    else:
        files["junctionTriggerRanges"] = ("catalogues/junction-trigger-ranges.json", dict(
            schema="original-map-junction-trigger-ranges/1",
            maps={map_id: dict(inputs=inputs, rows=junctions, unadmitted=[])}), None)
    speeds = authored_buffer_speeds(selected_signals)
    receipt["buffers"]["authoredAssets"] = list(speeds)
    if speeds:
        files["bufferSpeeds"] = ("catalogues/buffer-speeds.json", dict(schema="original-route-buffer-speeds/1",
            maps={map_id: dict(inputs={name: effective_digest(name) for name in ("native-source/route/mapfile.obs",
                "authored_route.trk")}, entries=speeds)}), None)
    try:
        if signal_registry_error is not None:
            raise signal_registry_error
        lighting_joins = {}
        signal = build_signal_admission(map_id, raw, track, {name: effective_bytes(name) for name in SIGNAL_INPUTS},
                                        signal_sources, lighting_joins=lighting_joins)
    except ValueError as error:
        pending["signalAdmission"] = str(error)
        gaps.append("signalAdmission: " + str(error))
    else:
        pending.pop("signalAdmission", None)
        signal["lightingJoins"] = lighting_joins
        files["signalAdmission"] = ("catalogues/signal-admission.json", signal, None)
        receipt["signalAdmission"] = signal["population"][map_id]
    commodity, compound_metadata, receipt["commodity"] = prepare_commodity_scene(assets, directory, map_id,
        route_kuid, raw, track, config_paths, scene_changes, prepared_source=industry_source,
        product_bindings=product_bindings, industry_candidates=industry_candidates)
    scene_changes.update(compound_metadata)
    files.update(commodity)
    held = receipt["commodity"]["held"]
    if held:
        reason = "; ".join(f"actor {row['actor']} ({row['kuid']}): {row['reason']}" if "actor" in row
                           else row["reason"] for row in held)
        gaps.append("Industry/Portal: " + reason)
        for kind in ("commodityProducts", "industryAttachments", "portalAttachments"):
            if kind not in commodity:
                pending[kind] = reason
    if sound_samples is not None:
        scenery = effective_bytes("source_scenery.json")
        with load_sound_providers(config_paths, raw, scenery, provider_choices=providers) as sounds:
            catalogue, samples = build_scenery_sounds(map_id, raw, scenery, sounds,
                source_path="native-source/route/mapfile.obs")
        sound_samples.update(samples)
        files["scenerySounds"] = ("catalogues/scenery-sounds.json", catalogue, None)
        receipt["scenerySounds"] = dict(placements=len(catalogue["placements"][map_id]),
            assets=len(catalogue["assets"]), uniqueSamples=len(samples), missingAssets=catalogue.get("missingAssets", []))
    else:
        pending["scenerySounds"] = "Scenery audio sample output was not requested"
    return files, pending, gaps, receipt


PLAYTEST_ROUTE_MEMBERS = (
    "authored_route.trk", "source_scenery.json", "scenery_assembly.json", "source_attachments.json",
    "trackside_scripts.json", "speedboards.json", "crossing_data.json", "special_records.json",
    "curve_geometry.json", "link_handles.json",
)


def playtest_source_pins(assets, map_id, staged):
    prefix = f"maps/{map_id}/"
    pins = {}
    for name in PLAYTEST_ROUTE_MEMBERS:
        if name in staged:
            pins[prefix + name] = sha256(staged[name]).hexdigest()
        elif (path := assets / prefix / name).is_file():
            pins[prefix + name] = sha256(path.read_bytes()).hexdigest()
    bridge = "catalog/source_bridge_specs.json"
    if (assets / bridge).is_file():
        pins[bridge] = sha256((assets / bridge).read_bytes()).hexdigest()
    return pins


def read_world_environment(path, map_id):
    raw = path.read_bytes()
    if len(raw) > 64 * 1024:
        raise ValueError("Route world environment exceeds 64 KiB")
    return validate_world_environment(json.loads(raw), map_id)


def validate_world_environment(value, map_id):
    if not isinstance(value, dict) or value.get("schema") != WORLD_ENVIRONMENT_SCHEMA or value.get("map") != map_id:
        raise ValueError("Route world environment names a different map or unknown schema")
    latitude = value.get("latitude")
    if type(latitude) not in (float, int) or not -90 <= latitude <= 90:
        raise ValueError("Route world environment needs an authored latitude from -90 through 90")
    words = value.get("lightingKeyWords")
    if not isinstance(words, list) or not 1 <= len(words) <= 32:
        raise ValueError("Route world environment needs one to 32 authored lighting rows")
    phases = []
    width = len(words[0]) if isinstance(words[0], list) else 0
    for row in words:
        if width not in (26, 28) or not isinstance(row, list) or len(row) != width or any(
                type(word) is not int or not 0 <= word <= 0xFFFFFFFF for word in row):
            raise ValueError("Route world environment lighting rows need matching 26- or 28-word binary32 layouts")
        floats = struct.unpack(f"<{width}f", struct.pack(f"<{width}I", *row))
        if not all(math.isfinite(sample) for sample in floats) or not 0 <= floats[0] < 1:
            raise ValueError("Route world environment lighting requires finite words and phases in [0, 1)")
        phases.append(floats[0])
    if len(set(phases)) != len(phases) or sum(a > b for a, b in zip(phases, phases[1:] + phases[:1])) > 1:
        raise ValueError("Route world environment phases must be distinct and ordered around one cycle")
    return value


AUTHORED_SESSION_CATALOGUES = {
    "authoredSessions": "original-authored-sessions/1",
    "authoredSessionPlacements": "original-authored-session-placements/1",
    "authoredSessionPrograms": "avd-m5-compiled-sessions/1",
}


def authored_session_catalogues(directory, map_id, members):
    """Seal caller-prepared authored catalogues without rewriting native or derived bytes."""
    if len(members) != len(AUTHORED_SESSION_CATALOGUES):
        raise ValueError("Authored profiles require a matching inventory, placement index and compiled programs")
    directory = directory.resolve(strict=True)
    declarations = {}
    documents = []
    for (kind, schema), path in zip(AUTHORED_SESSION_CATALOGUES.items(), members):
        source = path.resolve(strict=True)
        relative = source.relative_to(directory).as_posix()
        if not source.is_file() or path.is_symlink() or "\\" in relative or ":" in relative:
            raise ValueError(f"Invalid route-owned authored catalogue: {path}")
        raw = source.read_bytes()
        document = json.loads(raw)
        if document.get("schema") != schema:
            raise ValueError(f"The {kind} catalogue has the wrong schema")
        declarations[kind] = dict(file=relative, sha256=sha256(raw).hexdigest())
        documents.append(document)

    inventory, placements, programs = documents
    if set(inventory["routes"]) != {map_id}:
        raise ValueError("An authored inventory may declare only its own route")
    sessions = inventory["routes"][map_id]["sessions"]
    keys = {row["id"]: row["kuid"] for row in sessions}
    if len(keys) != len(sessions):
        raise ValueError("Duplicate authored inventory ID")

    def require_member(relative, identity):
        parts = relative.split("/")
        if parts[:2] != ["maps", map_id] or len(parts) < 3 or any(
                part in ("", ".", "..") or "\\" in part or ":" in part for part in parts):
            raise ValueError(f"Foreign authored profile member: {relative}")
        source = directory.joinpath(*parts[2:]).resolve(strict=True)
        if not source.is_relative_to(directory) or digest(source) != identity:
            raise ValueError(f"Authored profile member differs from its expected bytes: {relative}")

    population = {}
    for row in placements["profiles"]:
        identity = row["id"]
        if row["mapId"] != map_id or keys.get(identity) != row["kuid"] or identity in population:
            raise ValueError("The placement index contains a different or duplicate authored profile")
        require_member(row["placementPath"], row["placementSha256"])
        require_member(row["inputsPath"], row["inputsSha256"])
        population[identity] = (row["kuid"], row["sourceSha256"])
    compiled_ids = set()
    for row in programs["sessions"]:
        session_id = row["sessionId"]
        if session_id in compiled_ids:
            raise ValueError(f"Duplicate compiled session ID: {session_id}")
        compiled_ids.add(session_id)
        if row["route"] != map_id or population.get(session_id) != (row["kuid"], row["sourceSha256"]):
            raise ValueError("The compiled session differs from its authored placement source")
        require_member(row["dataPath"], row["dataSha256"])
    return declarations


def write(assets, map_id, files, pending, receipt, replace=False, scene_changes=None, sound_samples=None,
          authored_session_sources=None):
    directory = assets / "maps" / map_id
    declaration_path = directory / "route-catalogues.json"
    if declaration_path.exists() and not replace:
        raise FileExistsError(f"{declaration_path} exists; pass --replace to rebuild it")
    outputs = dict(scene_changes or {})
    catalogues = {}
    for kind, (relative, value, form) in files.items():
        data = compact_bytes(value)
        outputs[relative] = data
        catalogues[kind] = dict(file=relative, sha256=sha256(data).hexdigest(), **({"format": form} if form else {}))
    if authored_session_sources is not None:
        catalogues.update(authored_session_catalogues(directory, map_id, authored_session_sources))
    elif declaration_path.is_file():
        previous = read(declaration_path).get("catalogues", {})
        retained = {kind: previous[kind] for kind in AUTHORED_SESSION_CATALOGUES if kind in previous}
        if retained:
            if retained.keys() != AUTHORED_SESSION_CATALOGUES.keys():
                raise ValueError("The previous route-owned authored profile catalogue is incomplete")
            checked = authored_session_catalogues(directory, map_id, [directory / entry["file"] for entry in retained.values()])
            if checked != retained:
                raise ValueError("The previous authored profile catalogues differ from their declarations")
            catalogues.update(retained)
    if WORLD_ENVIRONMENT not in catalogues and declaration_path.exists():
        retained = read(declaration_path).get("catalogues", {}).get(WORLD_ENVIRONMENT)
        if retained is not None:
            relative = retained.get("file")
            if (not isinstance(relative, str) or "\\" in relative or ":" in relative or
                    Path(relative).as_posix() != relative or Path(relative).is_absolute() or ".." in Path(relative).parts):
                raise ValueError("The previous route-owned world environment has an invalid route path")
            path = directory / relative
            if not path.resolve(strict=True).is_relative_to(directory.resolve(strict=True)) or digest(path) != retained.get("sha256"):
                raise ValueError("The previous route-owned world environment differs from its declaration")
            read_world_environment(path, map_id)
            catalogues[WORLD_ENVIRONMENT] = retained
    world = catalogues.get(WORLD_ENVIRONMENT)
    receipt = dict(receipt, worldEnvironment=world or {"reason": "No route-owned environment supplied"})
    declaration = dict(schema=SCHEMA, map=map_id, catalogues=catalogues,
                       pending={kind: why for kind, why in pending.items() if kind not in catalogues},
                       playtestSources=playtest_source_pins(assets, map_id, outputs))
    declared = (json.dumps(declaration, indent=2) + "\n").encode()
    receipt = dict(receipt, declarationSha256=sha256(declared).hexdigest(), catalogues=catalogues,
                   pending=declaration["pending"],
                   stockFallback=[kind for kind in ALL_KINDS if kind not in catalogues and kind not in declaration["pending"]])
    outputs["catalogues/build-receipt.json"] = (json.dumps(receipt, indent=2) + "\n").encode()
    outputs["route-catalogues.json"] = declared
    with TemporaryDirectory(dir=directory, prefix=".route-catalogues-") as scratch:
        stage = Path(scratch)
        for name, data in outputs.items():
            path = stage / name
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(data)
        audio = assets / "sounds/scenery"
        for name, data in (sound_samples or {}).items():
            if not re.fullmatch(r"[0-9a-f]{64}\.(wav|ogg|mp3)", name) or sha256(data).hexdigest() != Path(name).stem:
                raise ValueError("Original scenery sample filename does not match its byte identity")
            target = audio / name
            if target.is_file():
                if target.read_bytes() != data:
                    raise ValueError("Existing scenery sample differs from its byte identity: " + name)
                continue
            audio.mkdir(parents=True, exist_ok=True)
            staged_sample = stage / name
            staged_sample.write_bytes(data)
            os.replace(staged_sample, target)
        for name in outputs:
            path = directory / name
            path.parent.mkdir(parents=True, exist_ok=True)
            os.replace(stage / name, path)
    return declaration, receipt


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--assets", type=Path, required=True, help="TrainzResources root holding maps/<id>/ (changed in place)")
    parser.add_argument("--map", required=True)
    parser.add_argument("--configs", type=Path, nargs="*", default=None,
                        help="JA archives, CDPs or KUID folders with the route's asset configs (default: mobile Base.ja and builtin/*.ja)")
    parser.add_argument("--elf", type=Path, help="replay the retained Trackside search-limit proof against this original ELF")
    parser.add_argument("--compound-layout", type=Path, help="installed turntable layout captured from this source route and catalogue")
    parser.add_argument("--fixed-track-source", type=Path, action="append", default=[],
                        help="exact Classic fixed-track model archive or folder for this saved route")
    parser.add_argument("--attachment-projection", type=Path, action="append", default=[],
                        help="original Junction or signal coordinates projected by the native route traversal")
    parser.add_argument("--installed-trackside-reference", type=Path,
                        help="verified same-map scene with captured installed Trackside placement poses")
    parser.add_argument("--industry-source", type=Path, help="typed industry source evidence bound to this original route")
    parser.add_argument("--industry-provider", action="append", default=[], metavar="KUID",
                        help="installed industry KUID to check for an explicitly declared obsolete source KUID")
    parser.add_argument("--product-bindings", type=Path, help="product revision selections bound to this original route")
    parser.add_argument("--world-environment", type=Path, help="authored latitude and binary32 diurnal keys for this route")
    parser.add_argument("--authored-session-catalogues", nargs=3, type=Path,
                        metavar=("INVENTORY", "PLACEMENTS", "PROGRAMS"),
                        help="matching prepared authored catalogues already under this route")
    parser.add_argument("--replace", action="store_true")
    args = parser.parse_args(argv)
    environment = read_world_environment(args.world_environment, args.map) if args.world_environment else None
    config_paths = args.configs if args.configs else DEFAULT_CONFIGS
    scene_changes, sound_samples = {}, {}
    files, pending, gaps, receipt = build(args.assets, args.map, config_paths, args.elf, scene_changes,
        args.compound_layout, args.industry_source, args.product_bindings, sound_samples,
        [read(path) for path in args.attachment_projection], args.installed_trackside_reference, args.industry_provider,
        args.fixed_track_source)
    if environment is not None:
        files[WORLD_ENVIRONMENT] = (WORLD_ENVIRONMENT_FILE, environment, None)
    declaration, receipt = write(args.assets, args.map, files, pending, receipt, args.replace, scene_changes, sound_samples,
                                 args.authored_session_catalogues)
    print(json.dumps(dict(map=args.map, catalogues={k: v["file"] for k, v in declaration["catalogues"].items()},
                          pending=declaration["pending"], gaps=gaps,
                          names=receipt["names"],
                          staticScene={key: value for key, value in receipt["staticScene"].items()
                                       if key in ("admittedActors", "addedParts", "animatedParts", "pending")},
                          attachedScene={key: value for key, value in receipt["attachedScene"].items()
                                         if key in ("admittedActors", "addedParts", "pending")},
                          compounds={key: receipt["compounds"][key] for key in ("turntables", "crossings", "fixedTracks", "gaps")},
                          restrictions=receipt.get("restrictions"),
                          triggers=receipt.get("triggers", {}).get("windows"), junctions=receipt["junctions"]["windows"],
                          trackDirection=receipt.get("trackDirection")), indent=2))
    return 0


if __name__ == "__main__":
    sys.exit(main())
