"""Build Classic route commodity and compound attachment catalogues from typed sources."""

from collections import Counter
from contextlib import ExitStack
from hashlib import sha256
import json
import math
from pathlib import Path
import re
import struct
from tempfile import TemporaryDirectory

from classic_compound_scene98 import graph_source
from classic_map_names98 import HEADER8, HEADER9, TRAILER9, records
from import_local_kuid98 import config_key, label, parse_jirf, read_config, safe_member, scalar, scan_inputs, scan_ja
from normalize_local_route_obs98 import packed_kuid
from read_legacy_route_obs98 import LegacyCompound, read_legacy_obs
from source_semantics62 import _array, _base


HERE = Path(__file__).resolve().parent
SPECIAL = "special_records.json"
SCENERY = "source_scenery.json"
INDUSTRIES = {b"DNIm", b"IUBm"}
NULL_RESOURCE = "-1:4294967295:127"
PRODUCT_BINDINGS = "trainzlab-classic-product-provider-bindings/1"


def digest(data):
    return sha256(data).hexdigest()


def compact(value):
    return (json.dumps(value, ensure_ascii=True, separators=(",", ":"), allow_nan=False) + "\n").encode()


def source_actors(obs):
    """Return original class, body proof, position, properties and serialized compound arrays."""
    if obs.startswith(HEADER8):
        for (offset, tag, _), actor in zip(records(obs), read_legacy_obs(obs), strict=True):
            if tag not in INDUSTRIES:
                continue
            body = actor.subclass
            if actor.tag != tag or not isinstance(body, LegacyCompound):
                raise ValueError(f"Original OBS8 compound framing differs at {offset}")
            h, v, x, y, z, yaw, pitch, _ = struct.unpack_from("<hh6f", actor.actor_wire, 1)
            yield dict(id=actor.id, offset=offset, wire=packed_kuid(actor.content, actor.packed_user),
                       tag=tag.decode(), name=actor.name, position=[h * 720 + x, z, -(v * 720 + y)],
                       rotation=yaw, pitch=pitch, properties={}, frameSha256=digest(actor.body),
                       indices=list(body.vertices), handles=list(body.stretches),
                       knots=[list(ref) for ref in body.knot_uses], tail=body.industry.hex())
        return
    if not obs.startswith(HEADER9) or not obs.endswith(TRAILER9):
        raise ValueError("Expected a supported Classic original OBS8 or OBS9")
    end = len(HEADER9)
    for offset, tag, end in records(obs):
        if tag not in INDUSTRIES:
            continue
        raw = obs[offset + 16:end]
        pose, at = _base(raw)
        if at + 4 > len(raw) or struct.unpack_from("<I", raw, at)[0] != 0:
            raise ValueError(f"Unknown Classic compound header at {offset}")
        indices, at = _array(raw, at + 4)
        handles, at = _array(raw, at)
        knots, at = _array(raw, at, 2)
        actor, = struct.unpack_from("<I", obs, offset - 4)
        wire = packed_kuid(*struct.unpack_from("<II", obs, offset + 4))
        pose_at = 9 + (16 + struct.unpack_from("<I", raw, 21)[0] if raw[8] else 0)
        pitch, = struct.unpack_from("<f", raw, pose_at + 21)
        yield dict(id=actor, offset=offset, wire=wire, tag=tag.decode(), name=pose["name"],
                   position=pose["position"], rotation=pose["rotationRad"], pitch=pitch, properties=pose["chump"],
                   frameSha256=digest(raw), indices=indices, handles=handles, knots=knots, tail=raw[at:].hex())
    if end != len(obs) - len(TRAILER9):
        raise ValueError("Classic industry source scan did not reach the OBS9 trailer")


def prepared_assets(document, directory, route_kuid, obs, track, actors):
    """Admit retained typed providers only after joining their original route and actors."""
    if document is None:
        return {}, {}
    if (document["schema"] not in ("classic-compound-source/1", "northbay-ts10-industry-source/1") or
            document["routeKuid"] != route_kuid):
        raise ValueError("Prepared compound providers name another route or unsupported schema")
    inputs = document["inputs"]
    source_pins = {"native-source/route/mapfile.obs": digest(obs), "authored_route.trk": digest(track)}
    for name, expected in source_pins.items():
        if inputs.get(name) != expected:
            raise ValueError(f"Prepared compound providers differ from {name}")
    for name, expected in inputs.items():
        if name not in source_pins and digest(directory.joinpath(*safe_member(name).parts).read_bytes()) != expected:
            raise ValueError(f"Prepared compound source member differs: {name}")
    original = {row["id"]: row for row in actors}
    providers = {}
    for row in document["records"]:
        actor = original[row["recordId"]]
        provider = row["sourceKuid"]
        asset = document["assets"][provider]
        if (actor["offset"] != row["recordOffset"] or actor["tag"] != row["tag"] or
                actor["frameSha256"] != row["frameSha256"] or actor["wire"] != row["wireKuid"] or
                actor["name"] != row["name"] or actor["indices"] != row["vertexIndices"] or
                actor["handles"] != row["stretchHandles"] or actor["knots"] != row["knotUses"] or
                actor["tail"] != row["industryExtensionHex"] or
                [actor["position"][0], -actor["position"][2], actor["position"][1]] != row["nativePosition"] or
                [actor["rotation"], actor["pitch"]] != row["rotation"] or asset["sourceKuid"] != provider or
                label(config_key(asset["config"]["kuid"])) != provider or
                (provider != actor["wire"] and provider != row.get("officialBindingKuid"))):
            raise ValueError(f"Prepared compound claim differs from original actor {actor['id']}")
        if actor["id"] in providers:
            raise ValueError("Repeated prepared Classic compound actor")
        providers[actor["id"]] = provider
    return providers, document["assets"]


def models_from_config(folder, config):
    """Use the original default/attachment mesh entries and explicit highest-detail LM mesh."""
    table = config.get("mesh-table", {})
    refs = [row["mesh"] for name, row in table.items() if name in ("default", "attachments") and "mesh" in row]
    if not refs and scalar(config, "asset-filename"):
        refs = [scalar(config, "asset-filename") + ".im"]
    members = {path.relative_to(folder).as_posix().casefold(): path for path in folder.rglob("*") if path.is_file()}
    models = {}
    for ref in refs:
        member = safe_member(ref)
        if member.suffix.casefold() == ".lm":
            key = member.as_posix().casefold()
            descriptor = members.get(key) or members.get(key + ".txt")
            if descriptor is None:
                raise ValueError(f"Original attachment LOD file is unavailable: {ref}")
            text = descriptor.read_text(encoding="utf-8-sig")
            choices = re.findall(r'mesh\s*\(\s*"([0-9.]+)"\s*\)\s*\{\s*name\s*=\s*"([^"]+)"\s*;\s*\}',
                                 text, flags=re.IGNORECASE)
            if not choices or len(choices) != len(re.findall(r"\bmesh\s*\(", text, re.IGNORECASE)):
                raise ValueError(f"Original attachment LOD declaration is unsupported: {ref}")
            step = max(float(score) for score, _ in choices)
            selected, = (name for score, name in choices if float(score) == step)
            member = member.parent / safe_member(selected)
        model = members.get(member.as_posix().casefold())
        if model is None:
            raise ValueError(f"Original attachment mesh is unavailable: {member}")
        models[member.as_posix()] = model.read_bytes()
    return models


def read_assets(paths, wanted, *, frames):
    """Resolve exact configured KUID revisions with the importer and keep only admitted data."""
    found, errors = {}, []
    with ExitStack() as scope:
        for path in paths:
            if not path.is_file() and not path.is_dir():
                continue
            rows = (scan_ja(path, scope, requested=wanted - found.keys(), errors=errors)
                    if path.suffix.lower() == ".ja" else scan_inputs([path], scope, errors))
            for source in rows:
                if source.key not in wanted or source.key in found:
                    continue
                with TemporaryDirectory(dir=HERE, prefix=".classic-commodity-asset-") as temporary:
                    directory = Path(temporary) / "source"
                    source.extract(directory)
                    config_file = next((leaf for leaf in directory.iterdir()
                                        if leaf.name.casefold() in ("config.chump", "config.txt")), None)
                    if config_file is None:
                        raise ValueError("Original compound source lost its config member")
                    prepared = dict(config=source.config, sourceKuid=label(source.key), sourceMember=config_file.name,
                                    sourceSha256=digest(config_file.read_bytes()), archive=str(path), origin=source.origin)
                    if frames:
                        try:
                            nodes = {}
                            models = models_from_config(directory, source.config)
                            for mesh in models.values():
                                for node in parse_jirf(mesh)["attachments"]:
                                    if nodes.setdefault(node["name"], node) != node:
                                        raise ValueError(f"Original meshes disagree on attachment {node['name']}")
                            prepared.update(attachments=list(nodes.values()),
                                            meshFiles={name: digest(raw) for name, raw in models.items()})
                        except (ValueError, KeyError) as exc:
                            prepared.update(attachments=[], attachmentGap=str(exc))
                    found[source.key] = prepared
            if found.keys() == wanted:
                break
    return {label(key): row for key, row in found.items()}, errors


def track_chains(actor, config, links):
    definitions = config.get("attached-track", {})
    serialized, handles = actor["indices"], actor["handles"]
    knots = [reference[0] for reference in actor["knots"]]
    if not definitions or not handles or len(set(handles)) != len(handles):
        raise ValueError("No complete original fixed-track membership")
    pairs = {}
    for handle in handles:
        if handle not in links:
            raise ValueError(f"Original fixed track handle is missing: {handle}")
        link = links[handle]
        pair = frozenset((link["knotA"], link["knotB"]))
        pairs.setdefault(pair, []).append(handle)
    tracks, start = [], 0
    for name, row in definitions.items():
        v = row["vertices"]
        if list(v) != [str(index) for index in range(len(v))]:
            raise ValueError("Original track vertices have an unreviewed index layout")
        stop = start + len(v)
        indices = serialized[start:stop]
        if len(indices) != len(v) or len(indices) < 2 or any(index >= len(knots) for index in indices):
            raise ValueError("Original fixed-track node array differs from the track config")
        fixed = [knots[index] for index in indices]
        chain_handles = []
        for a, b in zip(fixed, fixed[1:]):
            candidates = pairs.get(frozenset((a, b)), [])
            if len(candidates) != 1:
                raise ValueError("Original fixed-track pair has no unique source handle")
            chain_handles.extend(candidates)
        tracks.append(dict(trackSpec=name, attachments=list(v.values()), handles=chain_handles,
                           knots=fixed, sourceIndices=indices))
        start = stop
    if start != len(serialized) or [handle for row in tracks for handle in row["handles"]] != handles:
        raise ValueError("Fixed-track config omits or reorders original handles")
    return tracks


def attachment_frames(config, asset, tracks):
    names = {name for track in tracks for name in track["attachments"]}
    for trigger in config.get("attached-trigger", {}).values():
        radius = scalar(trigger, "radius")
        if not isinstance(radius, (int, float)) or not math.isfinite(radius) or radius < 0:
            raise ValueError("Invalid original industry trigger radius")
        names.add(trigger["att"])
    by_name = {}
    for row in asset["attachments"]:
        name, position, orientation = row["name"], row["position"], row["orientation"]
        if (name in by_name or len(position) != 3 or len(orientation) != 9 or
                not all(map(math.isfinite, (*position, *orientation)))):
            raise ValueError("Invalid or ambiguous original mesh attachment")
        by_name[name] = dict(name=name, position=list(position), orientation=list(orientation))
    if names - by_name.keys():
        absent = ", ".join(sorted(names - by_name.keys()))
        raise ValueError(asset.get("attachmentGap", "Missing or conflicting attachment frames: " + absent))
    return list(by_name.values())


def product_keys(value):
    if not isinstance(value, dict):
        return
    for key, item in value.items():
        if key in ("product-kuid", "product") and isinstance(item, (dict, str)):
            yield config_key(item)
        elif key in ("allowed-products", "products") and isinstance(item, dict):
            for ref in item.values():
                yield config_key(ref)
        else:
            yield from product_keys(item)


def product_provider_choices(document, route_kuid, obs, track, wanted):
    if document is None:
        return {}, {}
    if isinstance(document, Path):
        document = json.loads(document.read_bytes())
    if (document["schema"] != PRODUCT_BINDINGS or document["routeKuid"] != route_kuid or
            document["originalObsSha256"] != digest(obs) or document["originalTrackSha256"] != digest(track)):
        raise ValueError("Product provider choices do not identify this original route")
    choices = {}
    for wire, provider in document["providers"].items():
        old = tuple(map(int, wire.split(":")))
        new = tuple(map(int, provider.split(":")))
        if (old not in wanted or wire != label(old) or len(new) != 3 or provider != label(new) or
                old[:2] != new[:2] or not old[2] <= new[2] <= 127):
            raise ValueError(f"Product provider must keep the authored content and allowed revision: {wire}")
        choices[old] = new
    pins = document["configSha256"]
    if pins.keys() != {label(key) for key in choices.values()} or any(
            re.fullmatch(r"[0-9a-f]{64}", value) is None for value in pins.values()):
        raise ValueError("Product provider choices lack their exact approved config hashes")
    return choices, pins


def prepare_commodity_scene(assets, directory, map_id, route_kuid, obs, track, config_paths,
                            scene_changes=None, prepared_source=None, product_bindings=None, industry_candidates=()):
    """Return builder catalogue definitions, scene bytes and exact source coverage."""
    def effective(name, default=None):
        if scene_changes is not None and name in scene_changes:
            return scene_changes[name]
        path = directory / name
        return path.read_bytes() if path.is_file() else default

    actors = list(source_actors(obs))
    evidence_directory = directory
    if isinstance(prepared_source, Path):
        evidence_directory = prepared_source.parent
        prepared_source = json.loads(prepared_source.read_bytes())
    providers, prepared = prepared_assets(prepared_source, evidence_directory, route_kuid, obs, track, actors)
    wanted = {tuple(map(int, row["wire"].split(":"))) for row in actors if row["wire"] != NULL_RESOURCE and
              row["id"] not in providers}
    local, errors = read_assets(config_paths, wanted, frames=True) if wanted else ({}, [])
    replacements = {}
    missing = {label(key) for key in wanted} - local.keys()
    if missing and industry_candidates:
        keys = {tuple(map(int, wire.split(":"))) for wire in industry_candidates}
        if any(len(key) != 3 for key in keys):
            raise ValueError("Industry provider selection requires full KUID revisions")
        candidates, provider_errors = read_assets(config_paths, keys, frames=True)
        errors.extend(provider_errors)
        for physical, candidate in candidates.items():
            config = candidate["config"]
            if scalar(config, "kind") != "industry":
                continue
            for value in config.get("obsolete-table", {}).values():
                saved = label(config_key(value))
                if saved not in missing:
                    continue
                if replacements.setdefault(saved, physical) != physical:
                    raise ValueError(f"Multiple supplied industries claim obsolete KUID {saved}")
                local[physical] = candidate
    available = {**local, **prepared}
    scenery = effective(SCENERY)
    if scenery is None:
        raise ValueError("Original compound admission requires the source scenery ledger")
    source_rows = json.loads(scenery)["records"]
    source_ledger = {row["recordId"]: row for row in source_rows if row["tag"] in ("DNIm", "IUBm") and
                     row.get("bank") != "session" and row.get("native_source_member") != "session/profile.obs"}
    if source_ledger.keys() != {row["id"] for row in actors}:
        raise ValueError("Industry source scenery ledger does not match the original compound population")
    links, _ = graph_source(track)
    old_special = effective(SPECIAL, b"[]")
    special = json.loads(old_special)
    by_offset = {row["offset"]: row for row in special if row.get("bank") != "session"}
    held, industries, attachments, portal_models, commodity_assets = [], [], {}, {}, {}
    products, used_handles = set(), set()
    for actor in actors:
        current = source_ledger[actor["id"]]
        wire = actor["wire"]
        kuid = wire.rsplit(":", 1)[0]
        if ((current["recordOffset"], current["tag"], current["kuid"]) != (actor["offset"], actor["tag"], kuid) or
                current.get("sourceKuid", wire) != wire):
            raise ValueError(f"Industry placement source differs for actor {actor['id']}")
        claim = dict(actor=actor["id"], kuid=wire)
        if wire == NULL_RESOURCE:
            held.append(dict(claim, reason="original null compound resource"))
            continue
        provider = providers.get(actor["id"], replacements.get(wire, wire))
        asset = available.get(provider)
        if asset is None:
            held.append(dict(claim, reason="exact original industry config or prepared provider is unavailable"))
            continue
        config = asset["config"]
        cls = scalar(config, "class")
        if actor["tag"] != "DNIm" or scalar(config, "kind") != "industry" or not cls or actor["pitch"] != 0:
            held.append(dict(claim, reason="compound needs a different typed runtime or pose transform"))
            continue
        try:
            chains = track_chains(actor, config, links)
            frames = attachment_frames(config, asset, chains)
        except (ValueError, KeyError) as exc:
            held.append(dict(claim, reason=str(exc)))
            continue
        if used_handles.intersection(actor["handles"]):
            raise ValueError(f"Original industries repeat fixed track ownership for actor {actor['id']}")
        used_handles.update(actor["handles"])
        mesh = dict(kuid=kuid, archive=asset["archive"], entry=asset["sourceMember"],
                    meshFiles=asset.get("meshFiles", {}), attachments=frames)
        model_table = portal_models if cls == "PortalTunnel" else attachments
        if model_table.setdefault(kuid, mesh) != mesh:
            raise ValueError("One legacy attachment key selects different physical providers: " + kuid)
        cfg = {**config, "attached-trigger": config.get("attached-trigger", {})}
        row = dict(kuid=kuid, revision=int(provider.rsplit(":", 1)[1]), config=cfg, source=dict(
            fullKuid=provider, archive=asset["archive"], entry=asset["sourceMember"], sha256=asset["sourceSha256"]))
        if commodity_assets.setdefault(kuid, row) != row:
            raise ValueError("One legacy commodity key selects different physical providers: " + kuid)
        offset, identity = actor["offset"], actor["id"]
        projected = dict(offset=offset, recordId=identity, tag="DNIm", kuid=kuid, sourceKuid=wire,
                         classification="portal" if cls == "PortalTunnel" else "industry", name=actor["name"],
                         position=actor["position"], rotationRad=actor["rotation"],
                         yawDeg=math.degrees(actor["rotation"]) % 360, chump=actor["properties"],
                         handles=actor["handles"], knotStates=actor["knots"], outletIndices=actor["indices"],
                         stateTrailerHex=actor["tail"], trackChains922=chains, runtimeSupported=False)
        if offset in by_offset:
            old = by_offset[offset]
            for name in ("recordId", "tag", "kuid", "name", "position", "rotationRad", "handles", "knotStates", "chump"):
                if old.get(name) != projected[name]:
                    raise ValueError(f"Existing source compound differs for actor {identity} in {name}")
            if "trackChains922" in old and old["trackChains922"] != chains:
                raise ValueError(f"Existing source compound chain differs for actor {identity}")
            if ("trackChains922" not in old and
                    (len(chains) > 1 or chains[0]["sourceIndices"] != list(range(len(actor["knots"]))))):
                old["trackChains922"] = chains
        else:
            special.append(projected)
        industries.append(dict(recordId=identity, recordOffset=offset, kuid=kuid, className=cls,
                               name=actor["name"], position=actor["position"], rotation=actor["rotation"],
                               properties=actor["properties"], queueConfig=config.get("queues", {}),
                               processConfig=config.get("processes", {}), sourceClassInitExecuted=False))
        products.update(product_keys(config.get("queues", {})))
        products.update(product_keys(config.get("processes", {})))
    product_providers, product_pins = product_provider_choices(product_bindings, route_kuid, obs, track, products)
    physical_products = {product_providers.get(key, key) for key in products}
    available_products, product_errors = (read_assets(config_paths, physical_products, frames=False)
                                            if physical_products else ({}, []))
    resolved, unresolved = [], {}
    for product in sorted(products):
        wire = label(product)
        base = wire.rsplit(":", 1)[0]
        physical = product_providers.get(product, product)
        source = available_products.get(label(physical))
        if source is None or scalar(source["config"], "kind") != "product":
            unresolved[base] = f"Original Product config {label(physical)} for request {wire} is unavailable"
            continue
        if product in product_providers and product_pins[label(physical)] != source["sourceSha256"]:
            raise ValueError(f"Approved Product provider config changed: {label(physical)}")
        row = dict(kuid=base, revision=physical[2], config=source["config"], source=dict(
            fullKuid=label(physical), archive=source["archive"], entry=source["sourceMember"], sha256=source["sourceSha256"]))
        if commodity_assets.setdefault(base, row) != row:
            raise ValueError("One legacy Product key selects different physical providers: " + base)
        if base not in resolved:
            resolved.append(base)
    if len(portal_models) > 1:
        held.append(dict(reason="legacy portal attachment schema requires one original portal asset"))
    changes = {}
    if special != json.loads(old_special) or effective(SPECIAL) is None:
        changes[SPECIAL] = compact(special)
    commodity = dict(schema="original-commodity-route-products/1",
                     qualification="Original placed compound properties and typed config/attachment data",
                     routes={map_id: dict(sourceScenerySha256=digest(scenery),
                        specialRecordsSha256=digest(changes.get(SPECIAL, old_special)), recordCount=len(source_rows),
                        sourceKuids=sorted({row["kuid"] for row in source_rows}), industries=industries)},
                     assets=commodity_assets, products=resolved, unresolvedProductReferences=unresolved)
    files = {}
    if industries or not actors:
        files["commodityProducts"] = ("catalogues/commodity-products.json", commodity, None)
        files["industryAttachments"] = ("catalogues/industry-attachments.json",
            dict(schema="original-industry-attachments83/1", assets=list(attachments.values())), None)
    if len(portal_models) == 1:
        files["portalAttachments"] = ("catalogues/portal-attachments.json",
            dict(schema="original-portal-attachments83/1", **next(iter(portal_models.values()))), None)
    elif not portal_models and not held:
        files["portalAttachments"] = ("catalogues/portal-attachments.json",
            dict(schema="original-portal-attachments83/1", attachments=[]), None)
    receipt = dict(sourceActors=len(actors), admitted=len(industries), sourceClassInitExecuted=False,
                   classes=dict(Counter(row["className"] for row in industries)), held=held,
                   industryAssets=len(attachments), portalAssets=len(portal_models), originalFixedTrackHandles=len(used_handles),
                   products=resolved, unresolvedProducts=unresolved,
                   productProviders={label(key): label(value) for key, value in product_providers.items()},
                   sourceErrors=[*errors, *product_errors][:20])
    if replacements:
        receipt["obsoleteIndustryProviders"] = {saved: dict(physicalKuid=physical, sha256=local[physical]["sourceSha256"])
                                               for saved, physical in sorted(replacements.items())}
    return files, changes, receipt
