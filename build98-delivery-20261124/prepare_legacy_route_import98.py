"""Prepare supported loose Classic maps for native route admission."""

from collections import Counter
from dataclasses import replace
from decimal import Decimal, InvalidOperation
from hashlib import sha256
import json
import math
from pathlib import Path
import re
import struct
import tempfile

from audit_trainz22_route_sources98 import refs, restricted
from import_local_kuid98 import data_root, is_tzarc_name, label, lock_store, make_source, read_config, scalar
from import_local_route98 import MIB, copy_member, hash_file, member
from import_local_stock98 import HEADER, SENTINEL, extent, vehicle_key
from normalize_local_route_obs98 import HEADER9, packed_kuid
from normalize_local_route_track98 import HEADER as TRK_HEADER, HEADER4 as TRK_HEADER4, validate_trk
from read_legacy_route_obs98 import HEADER as OBS8, HEADER7 as OBS7, read_legacy_obs
from plan_official_route_bindings98 import actor_usage
from prepare_classic_route_ground98 import prepare as prepare_ground
from prepare_external_route_geometry98 import native_inputs


SCHEMA = "trainzlab-native-loose-map-preparation/1"
CORE = {"mapfile.gnd", "mapfile.trk", "mapfile.obs"}
BANKS = CORE | {"mapfile.bmk", "mapfile.lyr", "mapfile.rlr", "mapfile.trc"}
CONFIGS = ("config.chump", "config.txt")
NULL_KUID = "-1:4294967295:127"
THUMBNAIL = re.compile(r"thumbnail(?:-[0-9]+)?\.jpg\Z", re.ASCII)
MAX_BUILD = Decimal("3.8")


def json_bytes(value):
    return (json.dumps(value, ensure_ascii=True, sort_keys=True, indent=2) + "\n").encode("utf-8")


def pin(payload):
    return {"bytes": len(payload), "sha256": sha256(payload).hexdigest()}


def source_members(source):
    names = {}
    for path in source.iterdir():
        name = path.name.casefold()
        if name.startswith(("mapfile.", "mapfile_")) and name not in BANKS:
            if is_tzarc_name(name):
                continue
            raise ValueError(f"Unsupported bank beside the loose Classic map: {path.name}")
        if name not in BANKS and name not in CONFIGS and not THUMBNAIL.fullmatch(name):
            continue
        if name in names:
            raise ValueError(f"Ambiguous loose map member: {path.name}")
        names[name] = member(source, path.name)
    if not CORE <= names.keys() and (config_path := next((names[name] for name in CONFIGS if name in names), None)):
        config = read_config(config_path.name, config_path.read_bytes())
        authored_stem = scalar(config, "asset-filename")
        if isinstance(authored_stem, str) and authored_stem and not any(c in authored_stem for c in "/\\:\0"):
            legacy_names = {authored_stem.casefold() + name[7:]: name for name in BANKS}
            for path in source.iterdir():
                if (name := legacy_names.get(path.name.casefold())) is not None:
                    if name in names and names[name] != path:
                        raise ValueError(f"Ambiguous loose map member: {path.name}")
                    names[name] = member(source, path.name)
    if not CORE <= names.keys() or not any(name in names for name in CONFIGS):
        raise ValueError("Expected loose Classic map config, ground, track and objects")
    return names


def map_config(source, members):
    configs = {}
    for name in CONFIGS:
        if name in members:
            raw = (source / name).read_bytes()
            if pin(raw) != members[name]:
                raise ValueError(f"Loose map config changed: {name}")
            config = read_config(name, raw)
            identity = make_source(str(source), None, config, None)
            try:
                build = Decimal(str(scalar(config, "trainz-build")))
            except InvalidOperation as error:
                raise ValueError("Invalid authored Trainz build") from error
            if identity.kind != "map" or not build.is_finite() or not 0 < build <= MAX_BUILD:
                raise ValueError("Expected a Classic map authored for Trainz build 3.8 or earlier")
            if reason := restricted(config):
                raise ValueError(f"Route source is rights-restricted: {reason}")
            configs[name] = (identity, build)
    if len({(identity.key, build) for identity, build in configs.values()}) != 1:
        raise ValueError("Loose map configs disagree on the route KUID or Trainz build")
    return next(iter(configs.values()))


def train_usage(data, track):
    if not data.startswith(HEADER) or not data.endswith(SENTINEL):
        raise ValueError("Expected an original class-9 map train bank")
    cursor = len(HEADER)
    stop = len(data) - len(SENTINEL)
    managers = {}
    while cursor < stop:
        if cursor + 48 > stop or data[cursor + 4:cursor + 8] != b"tCrt":
            raise ValueError("Invalid map train record framing")
        _, end = extent(data, cursor + 16)
        manager, = struct.unpack_from("<I", data, cursor)
        if end > stop or end < cursor + 48 or manager in managers:
            raise ValueError("Truncated map train or repeated manager ID")
        record = data[cursor:end]
        count, version, link, distance, forward = struct.unpack_from("<IIIfI", record, 28)
        if (not count or count > (len(record) - 48) // 17 or version != 0 or link not in track
                or not math.isfinite(distance) or distance < 0 or forward not in (0, 1)):
            raise ValueError(f"Unsupported formation or start coordinate for train {manager}")
        # The stock donor reader independently validates the class and all vehicle extents,
        # including the original manager and vehicle state passes.
        vehicle_key(record, count - 1)
        vehicles = []
        at = 48
        for _ in range(count):
            vehicles.append(packed_kuid(*struct.unpack_from("<II", record, at)))
            _, at = extent(record, at + 13)
        managers[manager] = dict(manager=manager, vehicles=vehicles, span=link, distance=distance,
                                 forward=bool(forward), trackKuid=track[link])
        cursor = end
    return list(managers.values())


def prepared_inputs(source, config):
    ground = (source / "mapfile.gnd").read_bytes()[:4]
    track = (source / "mapfile.trk").read_bytes()
    obs = (source / "mapfile.obs").read_bytes()
    if (ground not in (b"GND\x0b", b"GND\x0d", b"GND\x0e") or
            not track.startswith((TRK_HEADER, TRK_HEADER4)) or not obs.startswith((OBS7, OBS8, HEADER9))):
        raise ValueError("Expected supported Classic ground, track and scene banks")

    derived = {}
    for descriptor, binary in native_inputs(source):
        name = descriptor["file"]
        derived[name] = binary
        # The source member's own receipt carries provenance. Keep descriptors relocatable.
        descriptor["originalSource"] = "../source/" + Path(descriptor["originalSource"]).name
        derived[Path(name).with_suffix(".json").name] = json_bytes(descriptor)
    ground_report, ground_members = prepare_ground(source)
    derived.update(ground_members)
    derived["classic_ground.json"] = json_bytes(ground_report)

    _, track_rows = validate_trk(derived["authored_route.trk"])
    link_keys = {handle: packed_kuid(*struct.unpack_from("<II", derived["authored_route.trk"], offset + 4))
                 for tag, offset, handle in track_rows if tag in ("tSkt", "rBkt")}
    track_uses = Counter(link_keys.values())
    if obs.startswith(HEADER9):
        actors = actor_usage(obs)
    else:
        actors = {}
        for actor in read_legacy_obs(obs):
            actors.setdefault(packed_kuid(actor.content, actor.packed_user), Counter())[actor.tag.decode()] += 1
    train_file = source / "mapfile.trc"
    trains = train_usage(train_file.read_bytes(), link_keys) if train_file.is_file() else []
    vehicles = Counter(key for train in trains for key in train["vehicles"])
    paint = ground_report["paintResources"]
    declarations = {}
    non_kuid = {name for name in ("region", "water") if config.config.get(name) == "<NULL>"}
    region = config.config.get("region")
    named_region = isinstance(region, str) and bool(region) and "region" not in non_kuid and "<" not in region
    if named_region:
        non_kuid.add("region")
    dependency_source = (replace(config, config={k: v for k, v in config.config.items() if k not in non_kuid})
                         if non_kuid else config)
    for key, required in refs(dependency_source):
        key = label(key)
        if required or key not in declarations:
            declarations[key] = "required" if required else "optional"
    resources = [
        dict(kuid=key, declared=declarations.get(key), sourceNull=key == NULL_KUID,
             groundPaintSamples=paint.get(key, 0), trackSpans=track_uses.get(key, 0),
             objectTags=dict(actors.get(key, {})), vehicles=vehicles.get(key, 0))
        for key in sorted(declarations.keys() | paint.keys() | track_uses.keys() | actors.keys() | vehicles.keys())
    ]
    formats = dict(
        groundVersion=ground[3], groundBoards=len(ground_report["sections"]),
        trackVersion=2, trackLinks=len(link_keys), trackKnots=len(track_rows) - len(link_keys),
        objectsVersion=obs[0], objectRecords=sum(sum(tags.values()) for tags in actors.values()))
    if named_region:
        formats["namedRegion"] = region
    return derived, resources, trains, formats


def prior_preparation(destination, receipt):
    existing = json.loads(member(destination, "receipt.json").read_bytes())
    if any(existing.get(field) != value for field, value in receipt.items()):
        raise ValueError("Prepared loose map receipt differs from the current source")
    for folder, field in (("source", "members"), ("prepared", "prepared")):
        for name, expected in existing[field].items():
            digest, size = hash_file(member(destination, f"{folder}/{name}"), expected["bytes"])
            if (digest, size) != (expected["sha256"], expected["bytes"]):
                raise ValueError(f"Prepared loose map member no longer matches its receipt: {name}")
    return existing


def stage(source, state):
    if any(is_tzarc_name(part) for part in source.parts):
        raise ValueError("Unknown TZARC format")
    source_paths = source_members(source)
    editing = data_root(state) / "editing"
    inbox = member(editing, "native-map-inbox")
    inbox.mkdir(parents=True, exist_ok=True)
    with lock_store(editing), tempfile.TemporaryDirectory(dir=inbox, prefix=".prepare-") as scratch:
        staging = Path(scratch) / "payload"
        native = staging / "source"
        originals = {}
        budget = 512 * MIB
        for name, source_path in sorted(source_paths.items()):
            limit = min(budget, MIB if name in CONFIGS else 128 * MIB)
            digest, size = hash_file(source_path, limit)
            copy_member(source_path, native / name, digest, limit)
            originals[name] = {"bytes": size, "sha256": digest}
            budget -= size
        config, build = map_config(native, originals)
        key = label(config.key)
        digest = sha256(json_bytes(dict(mapKuid=key, members=originals))).hexdigest()
        receipt = dict(schema=SCHEMA, status="prepared", digest=digest, mapKuid=key,
                       displayName=config.name, trainzBuild=float(build), members=originals)
        destination = member(inbox, digest)
        if destination.exists():
            return {**prior_preparation(destination, receipt), "path": str(destination)}

        derived, resources, trains, formats = prepared_inputs(native, config)
        target = staging / "prepared"
        target.mkdir()
        for name, payload in derived.items():
            (target / name).write_bytes(payload)
        receipt.update(prepared={name: pin(data) for name, data in derived.items()},
                       resources=resources, trains=trains, formats=formats)
        (staging / "receipt.json").write_bytes(json_bytes(receipt))
        staging.rename(destination)
    return {**receipt, "path": str(destination)}
