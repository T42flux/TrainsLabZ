"""Derive a Classic route's default Signal admissions from original source bytes."""

from collections import Counter
from hashlib import sha256
import json
import math
import re
import struct

from import_local_kuid98 import chunks, config_key, read_config
from native_attachments import records, track_coordinate
from normalize_local_route_obs98 import HEADER9, TRAILER9, packed_kuid
from normalize_local_route_track98 import validate_trk
from read_legacy_route_obs98 import HEADER as HEADER8, read_legacy_obs
from source_semantics62 import _base


INPUTS = ("trackside_scripts.json", "source_scenery.json", "source_attachments.json")
NATIVE = "c4f0d3215ef3c10fd2ee817b425ff8403793fe24b59e8b764091ba8d14527a66"
SIGNAL = "240361e544666d222e7696e5157d0ce457c8349e5ae2115b14e827896090d166"
SELECTOR = dict(address="0x367d04", owner="MOSignalSpec virtual18", library="signal.gsl",
                className="Signal", condition="native authored script selector is empty", noLampOrModeInference=True)


def float_wire(value):
    if type(value) not in (float, int) or not math.isfinite(value):
        raise ValueError("Invalid MOSignal binary32 value")
    return struct.pack("<f", value)


def bits(value):
    return struct.unpack("<I", float_wire(value))[0]


def coordinate(handle, distance, forward):
    if type(handle) is not int or type(forward) is not bool or distance < 0:
        raise ValueError("Invalid MOSignal TrackCoordinate")
    return dict(handle=handle, distance=distance, distanceWord=bits(distance), forward=forward)


def signal_records(obs):
    """Yield original tag offsets, identities, full wire KUIDs and TrackCoordinates."""
    if obs.startswith(HEADER8):
        offset = len(HEADER8)
        for actor in read_legacy_obs(obs):
            if actor.tag == b"bOgs":
                yield offset + 4, actor.id, packed_kuid(actor.content, actor.packed_user), coordinate(*actor.track_coordinate)
            offset += 20 + len(actor.body)
        return
    if not obs.startswith(HEADER9) or not obs.endswith(TRAILER9):
        raise ValueError("Expected complete Classic OBS8 or OBS9 signal source")
    identities = set()
    end = len(HEADER9)
    bank_end = len(obs) - len(TRAILER9)
    for offset, tag, end in records(obs):
        actor, = struct.unpack_from("<I", obs, offset - 4)
        if actor in identities or end > bank_end:
            raise ValueError(f"Duplicate or truncated Classic OBS9 actor {actor}")
        identities.add(actor)
        if tag == b"bOgs":
            source = packed_kuid(*struct.unpack_from("<II", obs, offset + 4))
            _, tail = _base(obs[offset + 16:end])
            attached = track_coordinate(obs, {"tracksideOffset": offset + 16 + tail}, end)
            yield offset, actor, source, coordinate(attached["handle"], attached["distance"], attached["forward"])
    if end != bank_end:
        raise ValueError("Classic OBS9 records do not reach their exact trailer")


def selected_config(wire, evidence):
    raw, provenance = evidence
    source = provenance["sourceKuid"]
    if (not re.fullmatch(r"-?\d+:\d+:\d+", source) or source.rsplit(":", 1)[0] != wire.rsplit(":", 1)[0]
            or not provenance.get("archive") or len(raw) != provenance["bytes"]
            or sha256(raw).hexdigest() != provenance["sha256"]):
        raise ValueError(f"Selected MOSignal provider does not match its source proof: {wire}")
    compiled = raw.startswith(b"ACS$")
    cfg = read_config("config.chump" if compiled else "config.txt", raw)
    if cfg.get("kind") != "mosignal":
        raise ValueError(f"Typed OBS signal {wire} has a non-MOSignal config")
    selected_key = tuple(map(int, source.split(":")))
    requested_revision = int(wire.rsplit(":", 1)[1])
    legacy_builtin = selected_key[0] < 0 and requested_revision == 127
    config_identity = cfg.get("kuid")
    if (selected_key[2] < requested_revision and not legacy_builtin or
            config_identity != [selected_key[1]] and config_key(config_identity) != selected_key):
        raise ValueError(f"Original config KUID differs from the selected MOSignal provider: {wire}")
    if any(key in cfg and (not isinstance(cfg[key], str) or not cfg[key].strip()) for key in ("script", "class")):
        raise ValueError(f"Unsupported authored script selector on MOSignal {wire}")
    native = dict(nativeSpecType="MOSignalSpec", config=dict(provenance), originalConfig=cfg)
    if "script" not in cfg and "class" not in cfg:
        native["scriptDefault"] = dict(library="signal.gsl", libId="50538d7025ecad98", className="Signal",
                                       compiledSha256=SIGNAL, producer="MOSignalSpec virtual18 / 0x367d04")
    if "buffer-speed" in cfg:
        speeds = cfg["buffer-speed"]
        if not isinstance(speeds, list) or len(speeds) != 1 or bits(speeds[0]) >> 31:
            raise ValueError(f"Unsupported authored buffer-speed on MOSignal {wire}")
        if compiled:
            rows = [(kind, data) for name, kind, data, _ in chunks(raw[16:]) if name == "buffer-speed"]
            if len(rows) != 1 or len(rows[0][1]) != 4:
                raise ValueError(f"Unsupported binary buffer-speed storage on MOSignal {wire}")
            storage, data = rows[0]
            raw_speed, = struct.unpack("<I", data)
            allowed = {1: speeds[0], 2: bits(speeds[0])}
            if raw_speed != allowed.get(storage):
                raise ValueError(f"Decoded buffer-speed differs from original CHUMP bytes on {wire}")
            native["buffer"] = dict(speedBits=bits(speeds[0]), storageType=storage)
        else:
            native["buffer"] = dict(speedBits=bits(speeds[0]))
    return native


def index(rows, key):
    owners = {}
    for row in rows:
        value = row[key]
        if value in owners:
            raise ValueError(f"Duplicate MOSignal owner {key}={value}")
        owners[value] = row
    return owners


def registry_join(entry, actor, placement, mount, resolved, base):
    offset, identity = actor
    owner = entry["id"]
    if any(field in entry for field in ("sourceRecordId", "sourceRecordOffset", "placementIndex")):
        if (entry.get("sourceRecordId"), entry.get("sourceRecordOffset"), entry.get("placementIndex")) != (identity, offset, placement):
            raise ValueError(f"Registry signal {owner} has a different source owner")
    if any(field in entry for field in ("native_source_member", "native_source_id")):
        if (entry.get("native_source_member"), entry.get("native_source_id")) != ("route/mapfile.obs", identity):
            raise ValueError(f"Registry signal {owner} has a different native owner")
    if owner.startswith("native:route:") and owner != f"native:route:{identity}":
        raise ValueError(f"Registry signal {owner} has a different native owner")
    position = mount.get("resolvedPosition", mount["position"])
    host = entry["host"]
    exact = entry["world_pos"] == position and entry["yaw"] == mount["yaw"]
    legacy = (entry["world_pos"] == [round(struct.unpack("<f", float_wire(v))[0], 3) for v in position]
              and entry["yaw"] == round(struct.unpack("<f", float_wire(mount["yaw"]))[0], 5))
    if (entry["asset"]["kuid"] != base or host["source_handle"] != resolved["handle"]
            or host["source_distance"] != resolved["distance"] or not (exact or legacy)
            or host.get("source_forward", resolved["forward"]) != resolved["forward"]):
        raise ValueError(f"Registry signal {owner} differs from the projected source at offset {offset}")


def owner_aliases(aliases, pieces, owners):
    """Use explicit placement ownership before the retained legacy exporter order."""
    exact, legacy = {}, []
    covered = set()
    for entry in aliases:
        additional = ()
        if "placementIndex" in entry:
            placement = entry["placementIndex"]
        elif entry["id"].startswith("native:route:"):
            identity = int(entry["id"].rsplit(":", 1)[1])
            owner = owners.get(identity)
            if owner is None or not owner["placementIndices"]:
                raise ValueError(f"Registry signal {entry['id']} does not name an original mounted actor")
            placement, *additional = owner["placementIndices"]
        else:
            legacy.append(entry)
            continue
        claimed = {placement, *additional}
        if not claimed <= pieces.keys() or covered & claimed:
            raise ValueError(f"Registry signal {entry['id']} has a duplicate or missing source placement")
        covered.update(claimed)
        exact[placement] = entry
    if len(pieces) - len(covered) != len(legacy):
        raise ValueError("Original MOSignal placement count differs from the current registry")
    fallback = iter(legacy)
    for placement, piece in sorted(pieces.items()):
        if placement in exact or placement not in covered:
            yield placement, piece, exact[placement] if placement in exact else next(fallback)


def add_default_signal_aliases(registry, obs, mounts, providers):
    """Add the proved builtin receiver for mounted MOSignals without registry rows."""
    aliases = [row for row in registry["objects"] if row.get("asset", {}).get("asset_kind") == "mosignal"]
    by_actor = {row.get("native_source_id", row.get("sourceRecordId")) for row in aliases}
    legacy = {row["asset"]["kuid"] for row in aliases
              if "native_source_id" not in row and "sourceRecordId" not in row}
    attached = {row["recordOffset"]: row for row in mounts if row["tag"] == "bOgs"}
    added = []
    for offset, actor, wire, _ in signal_records(obs):
        base = wire.rsplit(":", 1)[0]
        model = attached.get(offset)
        if actor in by_actor or base in legacy or wire not in providers or not model or not model["placementIndices"]:
            continue
        spec = selected_config(wire, providers[wire])
        if "scriptDefault" not in spec:
            continue
        for placement in model["placementIndices"]:
            added.append(dict(id=f"classic-signal:{actor}:{placement}", kind="trackside", **{"class": "Trackside"},
                asset=dict(kuid=base, username=model.get("assetName", base), asset_kind="mosignal"),
                script=dict(library="trackside.gsl"), native_source_member="route/mapfile.obs", native_source_id=actor,
                sourceRecordId=actor, sourceRecordOffset=offset, placementIndex=placement,
                world_pos=model.get("resolvedPosition", model["position"]), yaw=model["yaw"],
                host=dict(source_handle=model["resolvedHandle"], source_distance=model["resolvedDistance"],
                          source_forward=model["resolvedForward"], facing=1 if model["resolvedForward"] else -1)))
    registry["objects"].extend(added)
    return len(added)


def build_signal_admission(map_id, obs, track, scene_inputs, providers, *, previous_owners=None, lighting_joins=None):
    """Return admission JSON data. Each provider is (raw config bytes, pinned provenance).

    The caller selects approved physical revisions and verifies archive integrity.
    Keys in providers are full saved wire KUIDs. Pass the final exact three scene
    byte streams and optionally a prior, same-map instances object to keep host order.
    """
    if not re.fullmatch(r"[a-z0-9][a-z0-9_-]*", map_id):
        raise ValueError("Invalid Signal catalogue map identifier")
    _, frames = validate_trk(track)
    handles = {identity for tag, _, identity in frames if tag in ("tSkt", "rBkt")}
    docs = {name: json.loads(scene_inputs[name]) for name in INPUTS}
    registry = docs[INPUTS[0]]["objects"]
    index(registry, "id")
    aliases = [row for row in registry if row.get("asset", {}).get("asset_kind") == "mosignal"]
    scenery = index(docs[INPUTS[1]]["records"], "recordOffset")
    attachments = index(docs[INPUTS[2]]["instances"], "recordOffset")
    pieces, owners, assets, counts, specs = {}, {}, {}, Counter(), {}
    for offset, actor, wire, source in signal_records(obs):
        if wire not in providers:
            raise ValueError(f"Original MOSignal {actor} has no selected config for {wire}")
        if wire not in specs:
            specs[wire] = selected_config(wire, providers[wire])
        spec = specs[wire]
        base = wire.rsplit(":", 1)[0]
        mount, placement = attachments.get(offset), scenery.get(offset)
        if any(row is None or row.get("tag") != "bOgs" or row.get("kuid") != base or
               row.get("sourceKuid", wire) != wire or row.get("recordId", actor) != actor for row in (mount, placement)):
            raise ValueError(f"Original MOSignal {actor} has no exact attachment and placement")
        provider_pin = mount.get("resolvedAsset", {}).get("configSha256")
        if provider_pin and provider_pin != spec["config"]["sha256"]:
            raise ValueError(f"Selected MOSignal {actor} does not match its attachment config hash")
        if "handle" in mount and coordinate(mount["handle"], mount["distance"], mount["forward"]) != source:
            raise ValueError(f"MOSignal {actor} attachment does not match its original TrackCoordinate")
        resolved = coordinate(mount["resolvedHandle"], mount["resolvedDistance"], mount["resolvedForward"])
        if source["handle"] not in handles or resolved["handle"] not in handles:
            raise ValueError(f"MOSignal {actor} is missing an original TRK owner")
        indices = placement["placementIndices"]
        if not indices or mount["placementIndices"] != indices or indices != sorted(indices):
            raise ValueError(f"Original MOSignal {actor} has no exact registry placement aliases")
        owners[actor] = dict(kuid=base, recordId=actor, recordOffset=offset, tag="bOgs", placementIndices=indices,
                             primaryPlacementIndex=indices[0], scriptRecordIds=[], sourceCoordinate=source,
                             resolvedCoordinate=resolved)
        for value in indices:
            if type(value) is not int or value < 0 or value in pieces:
                raise ValueError(f"Duplicate or invalid MOSignal placement index {value}")
            pieces[value] = (actor, mount, spec)
    groups, owner_kinds, legacy_bases = {}, {}, set()
    bindings = {}
    for placement, (actor, mount, spec), entry in owner_aliases(aliases, pieces, owners):
        group = owners[actor]
        base = group["kuid"]
        registry_join(entry, (group["recordOffset"], actor), placement, mount, group["resolvedCoordinate"], base)
        native_default = "scriptDefault" in spec
        kind = entry["kind"]
        if kind == "trackside" and native_default and entry["class"] == "Trackside" and entry["script"]["library"] == "trackside.gsl":
            if assets.setdefault(base, spec) != spec:
                raise ValueError(f"Multiple selected configs share one runtime MOSignal key: {base}")
            groups[str(actor)] = group
            group["scriptRecordIds"].append(entry["id"])
            owner_kind = "nativeOwners"
        elif (kind == "signal" and entry["class"] == "Signal" and entry["script"]["library"] == "signal.gsl"
              and entry["script"].get("libId") == "50538d7025ecad98"):
            cfg = spec["originalConfig"]
            if not native_default and (cfg.get("class") != "Signal" or
                                       cfg.get("script", "").casefold() not in ("signal", "signal.gs", "signal.gsl")):
                raise ValueError(f"Signal {actor} has an authored selector with no proved runtime receiver")
            owner_kind = "legacyDefaultOwners" if native_default else "authoredSelectorOwners"
            legacy_bases.add(base)
        else:
            raise ValueError(f"Signal {actor} needs a supported registry receiver for its original selector")
        if owner_kinds.setdefault(actor, owner_kind) != owner_kind:
            raise ValueError(f"Signal {actor} spans different runtime receiver kinds")
        if lighting_joins is not None:
            bindings[entry["id"]] = dict(kuid=base, primary=group["primaryPlacementIndex"],
                                         configSha256=spec["config"]["sha256"])
    if legacy_bases & assets.keys():
        raise ValueError("One MOSignal KUID has both registered and default-admission owners")
    ordered = {}
    for key, previous in (previous_owners or {}).items():
        if groups.get(key) != previous:
            raise ValueError(f"Previously admitted default Signal owner differs: {key}")
        ordered[key] = previous
    for key, row in groups.items():
        ordered.setdefault(key, row)
    counts.update(owner_kinds.values())
    counts.update(placementAliases=sum(len(row["scriptRecordIds"]) for row in ordered.values()),
                  historicalOwners=len(previous_owners or {}), originalOwners=len(owners))
    if lighting_joins is not None:
        lighting_joins.update(bindings)
    return dict(schema="original-default-signal-admission83/1", originalNativeSha256=NATIVE,
                originalSelector=dict(SELECTOR), assets=dict(sorted(assets.items())), instances={map_id: ordered},
                sourceInputs={f"assets/maps/{map_id}/{name}": sha256(scene_inputs[name]).hexdigest() for name in INPUTS},
                sourceProofs=dict(obsSha256=sha256(obs).hexdigest(), trackSha256=sha256(track).hexdigest()),
                population={map_id: dict(counts)})
