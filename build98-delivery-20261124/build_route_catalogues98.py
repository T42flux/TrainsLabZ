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
import struct
import sys
from tempfile import TemporaryDirectory

HERE = Path(__file__).resolve().parent
LAB = HERE.parent / "TrainsLabZ"
sys.path[:0] = [str(HERE)] + [str(LAB / relative) for relative in (
    "tools/content", "tools/research/scripts", "artifacts/build92-fix2-20261105")]

from import_local_kuid98 import SOURCE_ERRORS, label, scalar, scan_inputs, scan_ja  # noqa: E402
from native_attachments import TRACKSIDE_TAGS, records, special_scenery, track_coordinate  # noqa: E402
from normalize_local_route_obs98 import packed_kuid  # noqa: E402
from normalize_local_route_track98 import validate_trk  # noqa: E402
from source_semantics62 import _base  # noqa: E402
from stage_northbay_navigation98 import authored_policy, verify_native  # noqa: E402
from classic_map_names98 import build_map_names  # noqa: E402
from prepare_classic_scene_models98 import prepare_static_scene  # noqa: E402

SCHEMA = "trainzlab-route-catalogues/1"
CLASSIC_TRACKSIDE = "classic-2ost/1"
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
             "lighting", "lightingProfiles")
# Kinds this tool does not derive yet. Declared pending so every run lists them.
NOT_YET = {
    "signalAdmission": "default MOSignal admission is not derived by build_route_catalogues98.py yet",
    "commodityProducts": "Industry products are not derived by build_route_catalogues98.py yet",
    "scenerySounds": "placed SoundScripts are not derived by build_route_catalogues98.py yet",
}


def digest(path):
    return sha256(path.read_bytes()).hexdigest()


def compact_bytes(value):
    return (json.dumps(value, ensure_ascii=True, separators=(",", ":"), allow_nan=False) + "\n").encode()


def read(path):
    return json.loads(path.read_bytes())


def word(value):
    return struct.unpack("<I", struct.pack("<f", value))[0]


def actor_rows(raw):
    """Every OBS actor with its pose and, for track-attached tags, its saved track coordinate."""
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
                   position=(h * 720.0 + x, z, -(v * 720.0 + y)), yaw=math.degrees(yaw),
                   canUseYawOnly=pitch == 0, coordinate=coordinate)


def classify(config):
    """Navigation role of a 2Ost Trackside config, or None when the Classic reader has no rule for it."""
    kind, script_class = scalar(config, "kind"), scalar(config, "class")
    if kind == "scenery" and script_class in ("TrackMark", "Trigger"):
        role = script_class.lower()
    elif script_class is None and kind in ("scenery", "mospeedboard"):
        role = "speedboard" if kind == "mospeedboard" else "decoration"
    else:
        return None
    saved, limit = authored_policy(config)
    fields = dict(kind=kind)
    if scalar(config, "script") is not None:
        fields["script"] = scalar(config, "script")
    if script_class is not None:
        fields["class"] = script_class
    if saved is not None:
        fields["search-limit"] = saved
    return dict(config=fields, navigationRole=role, authoredSearchLimitWord=saved, searchLimit=limit,
                initializedSearchLimitMask=0x08000000 if limit else 0)


def resolve_configs(paths, wanted):
    """Exact configs for the wanted KUIDs from JA archives, CDPs and KUID folders."""
    found, sources, errors = {}, {}, []
    with ExitStack() as scope:
        for path in paths:
            if not path.exists():
                continue
            rows = (scan_ja(path, scope, requested=wanted - found.keys(), errors=errors)
                    if path.suffix.lower() == ".ja" else scan_inputs([path], scope, errors))
            for source in rows:
                if source.key not in wanted:
                    continue
                if source.key in found:
                    raise ValueError(f"More than one config for {label(source.key)}: {found[source.key][1]}, {source.origin}")
                found[source.key] = (source.config, source.origin)
                sources.setdefault(str(path), digest(path) if path.is_file() else "folder")
            if found.keys() >= wanted:
                break
    return found, sources, errors


def restriction_bank(mounts, by_offset, configs, classified, obs_sha, track_sha, attachment_sha, route_kuid):
    objects = []
    for mount in mounts:
        actor = by_offset[mount["recordOffset"]]
        wire = actor["kuid"]
        config, _ = configs[tuple(map(int, wire.split(":")))]
        policy = classified[wire]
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
        objects.append(dict(id=f"speedboard:{offset}", kind="trackside" if role == "decoration" else role,
                            asset=dict(kuid=mount["kuid"], username=policy["username"]), recordOffset=offset,
                            host=actor["coordinate"]["handle"], position=actor["position"], rotation=rotation,
                            speedLimitKmh=None if speed is None else 3.6 * speed, speedMps=speed))
    return dict(schema="authored-speedboards/1", routeKuid=route_kuid,
                source=dict(attachments=attachment_sha, originalObsSha256=obs_sha, originalTrackSha256=track_sha),
                objects=objects), None


def build(assets, map_id, config_paths, elf, scene_changes=None):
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
    attachments = read(directory / "source_attachments.json")["instances"]
    receipt = dict(map=map_id, routeKuid=route_kuid, obsSha256=digest(obs_path), trackSha256=digest(track_path),
                   actors=len(actors), tags=dict(Counter(row["tag"] for row in actors)))
    files, pending, gaps = {}, dict(NOT_YET), []

    def effective_bytes(name):
        return scene_changes[name] if name in scene_changes else (directory / name).read_bytes()

    def effective_digest(name):
        return sha256(effective_bytes(name)).hexdigest()

    def effective_read(name):
        return json.loads(effective_bytes(name))

    static_changes, static_receipt = prepare_static_scene(assets, directory, actors, config_paths, resolve_configs)
    scene_changes.update(static_changes)
    receipt["staticScene"] = static_receipt
    name_data = build_map_names(raw, track, route_kuid)
    scene_changes["external-map-names.json"] = compact_bytes(name_data)
    manifest["sourceRoute"]["config"] = "native-source/route"
    manifest["externalMapNames98"] = dict(manifest.get("externalMapNames98", {}),
        manifestSha256=effective_digest("external-map-names.json"),
        junctionSourceMembers={name: effective_digest(name) for name in ("source_scenery.json", "source_attachments.json")})
    scene_changes["manifest.json"] = compact_bytes(manifest)
    receipt["names"] = dict(actors=len(name_data["actors"]), cameras=len(name_data["cameras"]))

    # trackDirection: every 2Ost Trackside record joined to its mounted attachment and its config role.
    mounts = [row for row in attachments if row["tag"] == "2Ost"]
    trackside = {offset: row for offset, row in by_offset.items() if row["tag"] == "2Ost"}
    if {row["recordOffset"] for row in mounts} != trackside.keys():
        raise ValueError("The 2Ost records and the mounted Trackside attachments differ")
    wanted = {tuple(int(part) for part in row["kuid"].split(":")) for row in trackside.values()}
    configs, config_sources, config_errors = resolve_configs(config_paths, wanted)
    receipt.update(configSources=config_sources, configErrors=config_errors[:20])
    missing = sorted(wanted - configs.keys())
    classified, unsupported = {}, {}
    for key, (cfg, origin) in configs.items():
        policy = classify(cfg)
        if policy is None:
            unsupported[label(key)] = f"kind {scalar(cfg, 'kind')!r} class {scalar(cfg, 'class')!r}"
        else:
            # Same display name rule as the KUID importer's Source.name.
            classified[label(key)] = dict(policy, username=str(scalar(cfg, "username") or scalar(cfg, "asset-filename") or label(key)), origin=origin,
                                          configKind=scalar(cfg, "kind"))
    _, frames = validate_trk(track)
    links = {handle for tag, _, handle in frames if tag in ("tSkt", "rBkt")}
    instances, same_coordinate = [], defaultdict(list)
    if not missing and not unsupported:
        for mount in mounts:
            offset = mount["recordOffset"]
            record = trackside[offset]
            native, wire = record["coordinate"], record["kuid"]
            cfg, actor = classified[wire], record["recordId"]
            handle, distance, forward = (native[field] for field in ("handle", "distance", "forward"))
            if (mount["sourceKuid"] != wire or mount["name"] != record["name"] or handle not in links or
                    not math.isfinite(distance) or distance < 0 or
                    any(mount[field] != native[field] for field in ("handle", "distance", "forward", "sourceOffset"))):
                raise ValueError(f"Trackside cannot join its original placement and rail: {actor}")
            coordinate_offset = native["sourceOffset"]
            end = offset + 16 + struct.unpack_from("<I", raw, offset + 12)[0]
            subclass = raw[coordinate_offset - (13 if native["legacy"] else 5):end]
            distance_bits, = struct.unpack_from("<I", raw, coordinate_offset + 8)
            same_coordinate[(wire, handle, distance_bits)].append(dict(actor=actor, forward=forward))
            instances.append(dict(
                actor=actor, key=f"native:route:{actor}", tag=record["tag"], recordOffset=offset,
                wireKuid=wire, approvedKuid=wire, kind=cfg["config"]["kind"], scriptClass=cfg["config"].get("class"),
                role=cfg["navigationRole"], name=record["name"], handle=handle, distanceBits=distance_bits,
                forward=forward, sourcePoseWords=record["sourcePoseWords"], worldPosition=record["position"],
                rawCoordinateOffset=coordinate_offset, primaryWindowWords=native.get("legacyRangeWords"),
                subclassHex=subclass.hex(), subclassSha256=sha256(subclass).hexdigest(),
                specSearchLimitMask=cfg["initializedSearchLimitMask"]))
    else:
        reasons = [f"no config for {label(key)}" for key in missing[:12]] + \
                  [f"{key}: {why}" for key, why in sorted(unsupported.items())[:12]]
        pending["trackDirection"] = "2Ost Trackside needs configs or rules: " + "; ".join(reasons)
        pending["trackTriggerRanges"] = "needs the trackDirection rows"
        gaps.append(pending["trackDirection"])

    # trackTriggerRanges: Trigger and TrackMark primary windows. New Trigger owners join trackside_scripts.json.
    registry = effective_read("trackside_scripts.json")
    registry_changed = False
    if instances:
        existing = {row["id"]: row for row in registry["objects"]}
        by_attachment = {row["recordOffset"]: row for row in attachments}
        names = {row["recordId"]: row for row in effective_read("source_scenery.json")["records"]}
        windows, held, refused = [], [], []
        for row in instances:
            role = row["role"]
            if role == "speedboard":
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
            if role == "trigger":
                if key in existing:
                    if existing[key]["kind"] != role or existing[key]["asset"]["kuid"] != kuid or existing[key]["host"] != host:
                        raise ValueError(f"Existing trigger owner differs from its original event owner: {actor}")
                else:
                    if source["assetName"] != cfg["username"]:
                        raise ValueError(f"Trigger name differs from its config: {actor}")
                    registry["objects"].append(dict(id=key, kind=role, **{"class": cfg["config"]["class"]},
                        asset=dict(kuid=kuid, username=cfg["username"], asset_kind=cfg["config"]["kind"]),
                        native_source_member="route/mapfile.obs", native_source_id=actor,
                        world_pos=source["resolvedPosition"], yaw=source["yaw"], host=host))
                    registry_changed = True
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
                                   held=held, refused=refused)
        if refused:
            gaps.append(f"trackTriggerRanges: {len(refused)} Trigger/TrackMark owner(s) refused")
    if registry_changed:
        scene_changes["trackside_scripts.json"] = compact_bytes(registry)

    if instances:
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

    if instances:
        roles = Counter(row["role"] for row in instances)
        ledger = {name: effective_digest(name) for name in LEDGER}
        colocated = [dict(wireKuid=wire, handle=handle, distanceBits=distance, actors=owners)
                     for (wire, handle, distance), owners in sorted(same_coordinate.items()) if len(owners) > 1]
        route = dict(routeKuid=route_kuid, originalObsSha256=receipt["obsSha256"],
                     originalTrackSha256=receipt["trackSha256"], attachmentSha256=ledger[LEDGER[0]], ledger=ledger,
                     records=len(instances), concreteRecords=len(instances),
                     searchLimitedRecords=sum(bool(x["specSearchLimitMask"]) for x in instances),
                     roles=dict(roles), colocatedCoordinates=colocated, instances=instances)
        assets_out = {key: {k: v for k, v in item.items() if k != "origin"} for key, item in sorted(classified.items())}
        files["trackDirection"] = ("catalogues/track-direction.json", dict(
            schema="original-track-direction-assets/1", nativeContract=verify_native(elf), maps={map_id: route},
            assets=assets_out, sourceProofs=dict(configSources=config_sources)), CLASSIC_TRACKSIDE)
        receipt["trackDirection"] = dict(records=len(instances), roles=dict(roles),
                                         searchLimited=route["searchLimitedRecords"], colocated=len(colocated))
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
    for offset, tag, end in records(raw):
        if tag != b"bOnj":
            continue
        original = special_scenery(raw, offset, tag, end)
        saved = track_coordinate(raw, original, end)
        actual = wanted_joins.pop(offset, None)
        range_words = saved.get("legacyRangeWords")
        if (actual is None or original["kuid"] != actual["kuid"] or
                (saved["handle"], word(saved["distance"]), saved["forward"]) !=
                (actual["resolvedHandle"], word(actual["resolvedDistance"]), actual["resolvedForward"])):
            junction_refused.append(dict(recordOffset=offset, kuid=original["kuid"]))
            continue
        if range_words is None:
            no_primary.append(offset)
            continue
        if not saved["legacy"] or len(range_words) != 2:
            junction_refused.append(dict(recordOffset=offset, kuid=original["kuid"]))
            continue
        junctions.append(dict(kuid=original["kuid"], recordOffset=offset, sourceHandle=saved["handle"],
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
    return files, pending, gaps, receipt


def write(assets, map_id, files, pending, receipt, replace=False, scene_changes=None):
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
    declaration = dict(schema=SCHEMA, map=map_id, catalogues=catalogues,
                       pending={kind: why for kind, why in pending.items() if kind not in catalogues})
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
    parser.add_argument("--elf", type=Path, default=ELF)
    parser.add_argument("--replace", action="store_true")
    args = parser.parse_args(argv)
    config_paths = args.configs if args.configs else DEFAULT_CONFIGS
    scene_changes = {}
    files, pending, gaps, receipt = build(args.assets, args.map, config_paths, args.elf, scene_changes)
    declaration, receipt = write(args.assets, args.map, files, pending, receipt, args.replace, scene_changes)
    print(json.dumps(dict(map=args.map, catalogues={k: v["file"] for k, v in declaration["catalogues"].items()},
                          pending=declaration["pending"], gaps=gaps,
                          names=receipt["names"],
                          staticScene={key: value for key, value in receipt["staticScene"].items()
                                       if key in ("admittedActors", "addedParts", "pending")},
                          restrictions=receipt.get("restrictions"),
                          triggers=receipt.get("triggers", {}).get("windows"), junctions=receipt["junctions"]["windows"],
                          trackDirection=receipt.get("trackDirection")), indent=2))
    return 0


if __name__ == "__main__":
    sys.exit(main())
