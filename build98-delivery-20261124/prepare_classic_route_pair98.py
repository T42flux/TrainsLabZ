"""Prepare a loose Classic map and its exact authored profiles for portable admission."""

import argparse
from collections import Counter
from dataclasses import dataclass, replace
from decimal import Decimal, InvalidOperation
import json
from pathlib import Path
import re
import struct
from tempfile import TemporaryDirectory
from types import SimpleNamespace

from bind_classic_profile_rules98 import bind_rules
from classic_editor_working_banks98 import profile_working_banks, route_working_banks
from classic_profile_obs98 import bind_profile_obs
from prepare_classic_route_spline_inputs98 import companion_spline_role, prepare_route_spline_packages
from classic_profile_scenery98 import bind_profile_scenery, prepare_supplied_scenery, scenery_keys
from build_external_route_splines98 import export_geometry, track_members
from classic_route_bridge_lanes98 import bind_bridge_lanes, verify_bridge_projection, wire_key
from build_route_catalogues98 import main as build_catalogues
from import_local_kuid98 import config_key, label, read_config, reparse, rights_restricted, scalar, scan_cdp, scan_folder
from classic_profile_track98 import mate_profile_track
from plan_official_route_bindings98 import actor_records
from prepare_classic_route_ground98 import prepare as prepare_terrain
from classic_route_water98 import has_water_header, prepare_water
from prepare_external_route_geometry98 import native_inputs
from prepare_external_route_ground98 import classic_grid_binding, installed_ground, prepare as prepare_paint
from prepare_fresh_session_bundles98 import digest, encoded
from prepare_legacy_route_import98 import MAX_BUILD, source_members, train_usage
from prepare_classic_profile_vehicle_inputs98 import bind_profile_vehicles, prepare_profile_vehicle_packages
from prepare_route_authored_population98 import decode_map_population, prepare_population
from prepare_runtime_scene_package98 import prepare as seal
from stage_prepared_classic_playtest98 import sha
from classic_compact_profile_dat98 import inspect_compact_trains
from native_session import decode_session, editable_profile_envelope
from normalize_local_route_track98 import normalize_track
from source_semantics62 import session_inventory
from spline_semantics import validate_trk

SPLINE_FILES = dict(rail="track", road="roads", fence="fences", wire="wires", trees="trees", other="other")
PROFILE_FILES = ("config.chump", "profile.dat", "profile.obs", "profile.trk", "profile.lyr", "profile.rlr")
ROUTE_OPTIONAL_FILES = ("mapfile.lyr", "mapfile.rlr", "mapfile.trc")
ROUTE_EDITOR_FILES = ("config.chump", "mapfile.bmk")


def read(path):
    return json.loads(path.read_bytes())


def write_json(path, data):
    path.write_bytes((json.dumps(data, ensure_ascii=True, indent=2) + "\n").encode())


def exact_member(root, name):
    path = root / name
    if reparse(path) or not path.is_file() or not 0 < path.stat().st_size <= 256 * 1024 * 1024:
        raise ValueError(f"Invalid Classic source member: {path}")
    return path.read_bytes()


def config_identity(bank, kind):
    config = read_config("config.chump", bank["config.chump"])
    key = config_key(config["kuid"])
    if scalar(config, "kind") != kind or not str(scalar(config, "username", "")).strip():
        raise ValueError(f"Expected a named Classic {kind} asset")
    if (declared := scalar(config, "trainz-build")) is not None:
        try:
            build = Decimal(str(declared))
        except InvalidOperation as error:
            raise ValueError(f"Invalid authored Trainz build for {label(key)}") from error
        if not build.is_finite() or not 0 < build <= MAX_BUILD:
            raise ValueError(f"Classic {kind} {label(key)} declares an unsupported Trainz build {build}")
    if rights_restricted(config):
        raise ValueError(f"Source {label(key)} is rights-restricted")
    return config, key


def distinct_profile_families(keys):
    families = {}
    for key in keys:
        previous = families.get(key[:2])
        if previous == key:
            raise ValueError(f"Duplicate authored profile identity: {label(key)}")
        if previous is not None:
            raise ValueError(f"Select one revision of the authored profile family: {label(previous)} and {label(key)} "
                             "share one runtime session identity")
        families[key[:2]] = key


@dataclass(frozen=True)
class AuthoredProfileSource:
    key: tuple
    config: dict
    bank: dict

    @property
    def session(self):
        return "-".join(map(str, self.key[:2]))


def read_profile(root, route_key, route_objects_version=None):
    extra = sorted(member.name for member in root.iterdir()
                   if member.name.casefold().startswith(("profile.", "profile_")) and
                   member.name.casefold() not in PROFILE_FILES)
    if extra:
        raise ValueError("Unsupported native profile banks: " + ", ".join(extra))
    bank = {name: exact_member(root, name) for name in ("config.chump", "profile.dat")}
    config, key = config_identity(bank, "profile")
    if route_key == key or config_key(config["map-kuid"]) != route_key:
        raise ValueError(f"Profile {label(key)} must have its own identity and link to this exact map revision")
    for name in PROFILE_FILES:
        path = root / name
        if name not in bank and (path.exists() or path.is_symlink()):
            bank[name] = exact_member(root, name)
    dat = bank["profile.dat"]
    if dat.startswith(b"\x01\x00\x00\x00"):
        groups = inspect_compact_trains(dat, objects_version=route_objects_version)
        count = sum(row["declaredVehicles"] for row in groups)
        gaps = [f"Classic profile {label(key)}: DAT1 requires a legacy train, rule and clock reader "
                f"(compact train groups {len(groups)}, vehicle entries {count})"]
        for group in groups:
            if lead := group.get("leadPlacement"):
                gaps.append(f"Compact manager {group['manager']} lead placement: {label(lead['resource'])}, "
                            f"{lead['name']!r}, span {lead['coordinate']['handle']}")
        if absent := [name for name in PROFILE_FILES if name not in bank]:
            gaps.append("Absent original profile companions: " + ", ".join(sorted(absent)))
        raise ValueError("\n".join(gaps))
    return AuthoredProfileSource(key, config, bank)


def local_paint(paths, wanted):
    providers, faults = {}, []
    for path in paths:
        if reparse(path):
            raise ValueError(f"Local paint provider is an alias: {path}")
        if path.is_dir():
            rows, input_sha = [scan_folder(path)], sha(path / "config.chump")
        elif path.suffix.casefold() in (".cdp", ".cdp2"):
            rows, input_sha = scan_cdp(path, faults), sha(path)
        else:
            raise ValueError(f"Expected a loose ground folder or CDP/CDP2: {path}")
        for source in rows:
            key = label(source.key)
            if key not in wanted:
                continue
            if source.kind != "groundtexture" or rights_restricted(source.config) or key in providers:
                raise ValueError(f"Ambiguous, restricted or non-ground source for {key}")
            providers[key] = replace(source, origin=path.name), input_sha
    if faults:
        raise ValueError("Invalid local paint source:\n" + "\n".join(map(str, faults)))
    return providers


def spline_roles(assets, links, companion_roles=None):
    layers = ("catalog", "catalog/surveyor-splines98")
    registered = {name: read(assets / name / "spline_assets.json") for name in layers}
    roles, missing = {}, []
    for key, count in sorted(Counter(key for _, key in links.values()).items()):
        if local := companion_spline_role(companion_roles, key, count):
            roles[key] = local
            continue
        candidates = (key, wire_key(key))
        source = next(((name, k, data[k]) for k in candidates for name, data in registered.items() if k in data), None)
        if (source is None or source[2]["class"] not in (*SPLINE_FILES, "bridge") or
                not source[2].get("configSummary") or not source[2].get("meshes")):
            missing.append(key)
            continue
        name, catalogue_key, row = source
        roles[key] = dict(bindingKuid=key, catalogueKey=catalogue_key, spanCount=count, status="readable-config", role=row["class"],
                          roleEvidence="exact installed spline declaration", config=row["configSummary"],
                          bridgeChildIds=[], source=name + "/spline_assets.json")
    return roles, missing


def profile_inputs(path):
    raw = (path / "profile.dat").read_bytes()
    version, _, packets = editable_profile_envelope(raw)
    native = decode_session(path / "profile.dat", include_evidence=True, require_editor_trailer=True)
    semantics = session_inventory(path, rule_extent=packets[0] if version == 4 else None)
    return native, semantics


def source_identity_ceiling(frames, route_obs, profile_dat, profile, semantics):
    track = max((frame[2] for frame in frames), default=0)
    route_actors = max((row[0] for row in actor_records(route_obs)), default=0)
    profile_actors = max((row["recordId"] for row in semantics["objects"]), default=0)
    profile_scenery = max((row["id"] for row in semantics.get("staticScenery", {}).get("actors", [])), default=0)
    profile_rules = max((row["recordId"] for row in semantics["rules"]), default=0)
    managers = max((struct.unpack_from("<I", profile_dat, train["sourceTrainOffset"] - 4)[0]
                    for train in profile["trains"]), default=0)
    # Prepared profile metadata stores the largest source ID. The runtime
    # allocator starts at the next ID and persists that exclusive cursor.
    ceiling = max(track, route_actors, profile_actors, profile_scenery, profile_rules, managers)
    if ceiling >= 0xfffffffe:
        raise ValueError("Classic authored source identities leave no room for runtime allocation")
    return ceiling


def authored_profile(assets, route, map_id, route_key, profile_key, profile_id, config, bundle, ceiling, semantics,
                     contacts, bound_rules, profile_topology, separate, map_trc=None):
    prefix = f"maps/{map_id}/authored" + (f"/{profile_id}" if separate else "")
    title, description = scalar(config, "username"), scalar(config, "description", "")
    descriptors, programs, native_programs, categories = bound_rules
    count = len(descriptors)
    native_count = sum("blockedProgramKey" in row for row in descriptors)
    dat = bundle / "session/profile.dat"
    source_sha = sha(dat)
    placement, inputs, train_count, vehicle_count = prepare_population(
        route if profile_topology is None else route / "authored-track" / profile_id,
        map_id, dat, profile_key, semantics, contacts.__getitem__, map_trc=map_trc)
    parts = {}

    def emit(name, data):
        path = f"{prefix}/{name}"
        (assets / path).write_bytes(data)
        parts[path] = digest(data)
        return path

    (assets / prefix).mkdir(parents=True)
    place, initial = emit("placement.json", placement), emit("vehicle-inputs.json", inputs)
    inventory = dict(id=profile_id, kuid=profile_key, name=title, description=description, trainCount=train_count,
                     vehicleCount=vehicle_count, ruleCount=count, unresolvedRules=0, tutorial=False)
    population = dict(mapId=map_id, id=profile_id, kuid=profile_key, sourceSha256=source_sha,
                      identityCeiling=ceiling, placementPath=place, placementSha256=parts[place],
                      inputsPath=initial, inputsSha256=parts[initial], trains=train_count, vehicles=vehicle_count,
                      **({"trackTopology98": profile_topology} if profile_topology is not None else {}))
    data = emit("session.json", encoded(dict(schema="original-authored-session/1", id=profile_id,
        kuid=profile_key, name=title, routeKuid=route_key, sourceSha256=source_sha, config={}, semantics=semantics)))
    entry = dict(sessionId=profile_id, route=map_id, routeKuid=route_key, kuid=profile_key, name=title,
        sourceSha256=source_sha, dataPath=data, dataSha256=parts[data], ruleCount=count, compiledRules=count-native_count,
        blockedRules=native_count,
        roots=semantics["roots"], **categories, rules=descriptors)
    if descriptors:
        entry.update(treeVersion=semantics["scenarioTreeVersion"],
                     classes=sorted({row["scriptClass"] for row in descriptors}),
                     programRefs=[program["programKey"] for program in programs])
    entry["contentSha256"] = digest(encoded(entry))
    return inventory, population, entry, programs, native_programs


def authored_catalogues(route, map_id, profiles):
    inventory, placements, sessions, programs, blocked = zip(*profiles, strict=True)

    def program_index(groups):
        entries = {}
        for program in (item for group in groups for item in group):
            key = program["programKey"]
            if entries.setdefault(key, program) != program:
                raise ValueError(f"Conflicting compiled program shared by authored profiles: {key}")
        return entries

    admitted, native = program_index(programs), program_index(blocked)
    if duplicates := admitted.keys() & native.keys():
        raise ValueError("Authored profiles disagree on compiled program admission: " + ", ".join(sorted(duplicates)))
    compiled = dict(schema="avd-m5-compiled-sessions/1", sessions=sessions,
                    programs=[admitted[key] for key in sorted(admitted)],
                    blockedPrograms=[native[key] for key in sorted(native)],
                    coverage=dict(catalogSchema="original-authored-sessions/1", ok=True, sessionCount=len(sessions),
                                  **{name: sum(row[name] for row in sessions)
                                     for name in ("ruleCount", "compiledRules", "blockedRules")}))
    compiled["contentSha256"] = digest(encoded(compiled))
    documents = {
        "inventory.json": dict(schema="original-authored-sessions/1", routes={
            map_id: dict(defaultSession=inventory[0]["id"], sessions=inventory)}),
        "placements.json": dict(schema="original-authored-session-placements/1", profiles=placements),
        "programs.json": compiled,
    }
    paths = []
    for name, document in documents.items():
        path = route / "authored" / name
        path.write_bytes(encoded(document))
        paths.append(path)
    return paths


def write_profile_topology(stock, route, sources, base, route_bank, profile, track, roles, scratch):
    if track is None:
        return None
    graph_source = scratch / "profile-graph.trk"
    graph_source.write_bytes(track.graph)
    geometry = scratch / "profile-projected"
    export_geometry(sources, graph_source, geometry, roles, bridge_lanes={})
    projected_members = ("track.bin", "curve_geometry.json", "link_handles.json")
    placement = route / "authored-track" / profile.session
    placement.mkdir(parents=True)
    for member in projected_members:
        (geometry / member).rename(placement / member)
    exact_banks = {f"{scope}/{name}": digest(data) for scope, bank in (
        ("route", route_bank), ("session", profile.bank)) for name, data in bank.items()}
    return dict(schema="classic-authored-profile-track/1", graphSha256=digest(track.graph),
                baseTrackSha256=digest(base), bundleMembers=exact_banks,
                stockBridgeCatalogueSha256=sha(stock / "catalog/source_bridge_specs.json"),
                placementGeometry={member: sha(placement / member) for member in projected_members})


def prepare(options):
    if options.output.exists() or not options.output.parent.is_dir():
        raise ValueError("Choose a new output directory beneath an existing parent")
    if not re.fullmatch(r"[a-z0-9][a-z0-9-]{0,79}", options.map_id):
        raise ValueError("Map ID must contain lowercase ASCII letters, digits or hyphens")
    profile_roots = (options.profile_source, *getattr(options, "additional_profiles", ()))
    if any(reparse(root) or not root.is_dir() for root in (options.map_source, *profile_roots)):
        raise ValueError("Map and profile inputs must be original loose folders")
    map_members = source_members(options.map_source)
    route_bank = {name: exact_member(options.map_source, member.name) for name, member in sorted(map_members.items())}
    route_config, route_key = config_identity(route_bank, "map")
    route_objects = route_bank["mapfile.obs"]
    route_objects_version = int.from_bytes(route_objects[:4], "little")
    gaps = []
    if missing := set(ROUTE_EDITOR_FILES) - route_bank.keys():
        gaps.append("Missing native editor map members: " + ", ".join(sorted(missing)))
    profiles = []
    for root in profile_roots:
        try:
            profiles.append(read_profile(root, route_key, route_objects_version))
        except ValueError as error:
            gaps.append(str(error))
    absent_route = sorted(set(ROUTE_OPTIONAL_FILES) - route_bank.keys())
    if gaps:
        if absent_route:
            gaps.insert(0, "Absent original map companions: " + ", ".join(absent_route))
        raise ValueError("\n".join(gaps))
    profiles.sort(key=lambda profile: profile.key)
    distinct_profile_families(profile.key for profile in profiles)
    separate = len(profiles) > 1
    stock = options.assets
    source_profiles = {profile.session: profile.bank for profile in profiles}
    route_additions = route_working_banks(route_bank, stock)
    working_route = route_bank | route_additions
    profile_additions = {profile.session: profile_working_banks(profile.bank, working_route, stock) for profile in profiles}
    profiles = [replace(profile, bank=profile.bank | profile_additions[profile.session]) for profile in profiles]
    stock_registry = (stock / "manifest.json").read_bytes()
    map_id = options.map_id
    if any(row["id"] == map_id for row in json.loads(stock_registry)["maps"]):
        raise ValueError(f"Map ID is already registered: {map_id}")
    style_materials = read(options.track_materials)
    material_count = len(read(stock / "catalog/manifest.json")["materials"])
    if set(style_materials) != {"rail", "sleeper", "ballast"} or any(
        type(slot) is not int or not 0 <= slot < material_count
        for slot in style_materials.values()
    ):
        raise ValueError("Track materials must name three valid installed catalogue material IDs")
    route_kuid = label(route_key)
    with TemporaryDirectory(dir=options.output.parent, prefix=".classic-route-pair-") as scratch:
        home = Path(scratch) / "prepared"
        assets = home / "source"
        route = assets / "maps" / map_id
        sources = route / "native-source/route"
        def write_bank(path, bank):
            path.mkdir(parents=True)
            for name, data in bank.items():
                (path / name).write_bytes(data)

        write_bank(sources, route_bank)
        bundles, profile_tracks, native_profiles = {}, {}, {}
        for profile in profiles:
            bundle = route / "surveyor/bundles" / profile.session
            bundles[profile.session] = bundle
            write_bank(bundle / "route", working_route)
            write_bank(bundle / "session", profile.bank)
            try:
                profile_tracks[profile.session] = mate_profile_track(working_route, profile.bank)
                native_profiles[profile.session] = profile_inputs(bundle / "session")
            except (ValueError, KeyError, struct.error) as error:
                raise ValueError(f"Classic profile {label(profile.key)}: {error}") from error

        (assets / "manifest.json").write_bytes(stock_registry)
        projected = [track.map_track for track in profile_tracks.values() if track is not None]
        map_track = projected[0] if projected else None
        if separate and map_track is not None:
            if len(projected) < len(profiles):
                projected.append(normalize_track(route_bank["mapfile.trk"]))
            if any(track != map_track for track in projected[1:]):
                raise ValueError("Authored profiles require different map track projections; no common native route graph")
        native = {}
        for descriptor, data in native_inputs(sources, map_track=map_track):
            binary = Path(descriptor["file"])
            native[binary.name] = data
            descriptor.pop("originalSource")
            write_json(route / binary.with_suffix(".json"), descriptor)
        ground, terrain = prepare_terrain(sources)
        for name, data in (native | terrain).items():
            (route / name).write_bytes(data)
        write_json(route / "classic_ground.json", ground)
        track = route / "authored_route.trk"
        raw = native[track.name]
        links, bridges = track_members(raw)
        profile_links = {key: track_members(value.graph)[0] for key, value in profile_tracks.items() if value is not None}
        spline_overlay, spline_companions = prepare_route_spline_packages(stock, (links, *profile_links.values()),
            getattr(options, "spline_sources", {}), getattr(options, "spline_package", ()), home, Path(scratch))
        roles, missing_splines = spline_roles(stock, links, spline_overlay)
        installed_paint = installed_ground(stock)
        needed_paint = ground["paintResources"].keys() - installed_paint.keys()
        paint = local_paint(options.paint_source, needed_paint)
        fallback_paint = classic_grid_binding(needed_paint, installed_paint, paint)
        gaps = {}
        if missing_splines:
            gaps["missing spline catalogue KUIDs"] = missing_splines
        if missing := needed_paint - paint.keys() - fallback_paint.keys():
            gaps["missing exact groundtexture KUIDs"] = sorted(missing)
        bridge_lanes, bridge_specs = {}, {}
        if bridges and not missing_splines:
            try:
                bridge_lanes, bridge_specs = bind_bridge_lanes(stock, raw, links, bridges, roles)
            except (OSError, ValueError, KeyError) as error:
                gaps["source bridge lane owners"] = str(error)
        map_trc = working_route["mapfile.trc"]
        map_train_usage = train_usage(map_trc, {handle: key for handle, (_, key) in links.items()})
        map_trains = decode_map_population(map_trc) if map_train_usage else []
        profile_trains = [train for profile, _ in native_profiles.values() for train in profile["trains"]]
        population = {"trains": map_trains + profile_trains}
        vehicle_packages = list(getattr(options, "vehicle_package", ()))
        vehicle_packages.extend(prepare_profile_vehicle_packages(
            population, getattr(options, "vehicle_sources", {}), stock, Path(scratch)))
        contacts, companions, missing_vehicles = bind_profile_vehicles(population, vehicle_packages, home, Path(scratch))
        if missing_vehicles:
            missing = set(missing_vehicles)
            if unresolved := [dict(row, missingVehicles=unavailable) for row in map_train_usage
                              if (unavailable := sorted(missing.intersection(row["vehicles"])))]:
                gaps["missing exact prepared map traincar KUIDs"] = unresolved
            if profile_missing := sorted(missing & {label(tuple(car["kuid"]))
                                                    for train in profile_trains for car in train["vehicles"]}):
                gaps["missing exact prepared profile traincar KUIDs"] = profile_missing
        scenery = set().union(*(scenery_keys(profile.bank["profile.obs"]) for profile in profiles))
        scenery_sources, scenery_companions = prepare_supplied_scenery(
            scenery, getattr(options, "profile_scenery_sources", {}), getattr(options, "scenery_source", ()),
            stock, home, Path(scratch))
        companions.update(scenery_companions)
        companions.update(spline_companions)
        profile_roles, profile_rules = {}, {}
        if provider_manifests := getattr(options, "rule_provider", ()):
            from classic_rule_provider_revisions98 import prepare_provider
            local_rule_providers = [prepare_provider(manifest) for manifest in provider_manifests]
        else:
            local_rule_providers = ()
        for profile in profiles:
            cohort_gaps = {} if separate else gaps
            _, semantics = native_profiles[profile.session]
            try:
                profile_rules[profile.session] = bind_rules(stock, semantics, local_rule_providers)
            except ValueError as error:
                cohort_gaps["profile rules"] = str(error)
            actor_links, actor_roles = links, roles
            if profile.session in profile_links:
                actor_links = profile_links[profile.session]
                actor_roles, missing_profile_splines = spline_roles(stock, actor_links, spline_overlay)
                profile_roles[profile.session] = actor_roles
                if missing_profile_splines:
                    cohort_gaps["missing profile graph spline catalogue KUIDs"] = missing_profile_splines
            try:
                bundle_path = bundles[profile.session].relative_to(assets).as_posix()
                static, missing_static = bind_profile_scenery(profile.bank, scenery_sources, bundle_path)
                handled = frozenset(row["id"] for row in static["actors"]) if static else frozenset()
                if handled:
                    semantics["staticScenery"] = static
                semantics["objects"], missing_objects = bind_profile_obs(
                    profile.bank["profile.obs"], stock, actor_links, actor_roles, handled_static=handled)
                if missing_static:
                    cohort_gaps["profile-local scenery"] = missing_static
                    missing_ids = {row["recordId"] for row in missing_static}
                    missing_objects = [row for row in missing_objects if row["recordId"] not in missing_ids]
                if missing_objects:
                    cohort_gaps["profile-local objects"] = missing_objects
            except (OSError, ValueError) as error:
                cohort_gaps["profile-local objects"] = str(error)
            if separate and cohort_gaps:
                gaps[label(profile.key)] = cohort_gaps
        water = None
        if (any(board["sourceWaterBytes"] > 4 for board in ground["sections"]) or
                has_water_header(route_bank["mapfile.gnd"], len(ground["sections"]))):
            try:
                water = prepare_water(sources, route_config, stock, route, options.config_source, Path(scratch))
            except ValueError as error:
                gaps["route water"] = str(error)
        if not links:
            gaps["missing route track"] = "A playable authored profile requires a bound route graph"
        if gaps:
            raise ValueError("Classic route/profile preparation has unresolved inputs:\n" + json.dumps(gaps, indent=2))

        geometry = Path(scratch) / "projected"
        export_geometry(sources, track, geometry, roles, bridge_lanes=bridge_lanes)
        for path in geometry.iterdir():
            path.rename(route / path.name)
        handles = read(route / "link_handles.json")
        if handles["unbound"] or {row["handle"] for row in handles["links"]} != set(links):
            raise ValueError("Projected rail did not retain every original link handle")
        active_classes = {row["class_"] for row in handles["links"]}
        other_spline_members = {stem: stem + ".bin" for kind, stem in SPLINE_FILES.items()
                                if kind != "rail" and kind in active_classes}
        bridge_manifest = {}
        if bridges:
            verify_bridge_projection(raw, links, roles, bridge_lanes, handles, read(route / "curve_geometry.json"))
            spec_file = route / "source_bridge_specs.json"
            write_json(spec_file, dict(schema="source-bridge-specs/1",
                                       routes={map_id: digest(raw)}, specs=bridge_specs))
            bridge_manifest = dict(externalBridgeSpecs98=dict(manifestSha256=sha(spec_file)))

        paint_dir = route / "external-ground-catalogue"
        prepare_paint(SimpleNamespace(source=sources, prepared=route, assets=stock, output=paint_dir),
                      receipt_name="classic_ground.json", exact_sources=paint, classic_grid_fallback=True)
        (route / "consists.bin").write_bytes(b"TLCP\x02\0\0\0" + bytes(12))
        coverage = dict(sourceHashes={name: digest(data) for name, data in route_bank.items()})
        absent_profiles = {label(profile.key): sorted(set(PROFILE_FILES) - source_profiles[profile.session].keys())
                           for profile in profiles}
        if absent_route or any(absent_profiles.values()):
            coverage["absentOriginalBanks"] = dict(route=absent_route, profiles=absent_profiles)
            coverage["derivedEditorBanks"] = dict(route={name: digest(data) for name, data in route_additions.items()},
                profiles={label(profile.key): {name: digest(data) for name, data in profile_additions[profile.session].items()}
                          for profile in profiles})
        write_json(route / "import_coverage.json", coverage)
        write_json(route / "manifest.json", dict(id=map_id, name=scalar(route_config, "username"),
            sourceRoute=dict(kuid=route_kuid, revision=route_key[2], config="native-source/route"), routePreparationOnly98=True,
            terrain="terrain.bin", track="track.bin", scenery="scenery.bin", consists="consists.bin", bridges2="bridges2.bin",
            linkHandles="link_handles.json", connectorPolicy="explicit", splineIdentityModel="record-prefix",
            linkVerdicts=[], trackMaterials=style_materials, **({"water": water} if water else {}), **bridge_manifest, **other_spline_members,
            splineClasses={key: dict(file=stem + ".bin", stylesFile=stem + "_styles.bin") for key, stem in SPLINE_FILES.items()},
            externalGroundCatalogue98=dict(manifestSha256=sha(paint_dir / "manifest.json"),
                                           sourceGndSha256=digest(route_bank["mapfile.gnd"]))))
        authored, editors, proof_profiles = [], [], []
        for profile in profiles:
            identity = label(profile.key)
            bundle = bundles[profile.session]
            track = profile_tracks[profile.session]
            native, semantics = native_profiles[profile.session]
            profile_scratch = Path(scratch) / profile.session if separate else Path(scratch)
            profile_scratch.mkdir(exist_ok=True)
            topology = write_profile_topology(stock, route, sources, raw, working_route, profile, track,
                                              profile_roles.get(profile.session), profile_scratch)
            _, frames = validate_trk(track.graph if track is not None else raw)
            ceiling = source_identity_ceiling(frames, route_bank["mapfile.obs"], profile.bank["profile.dat"],
                                              native, semantics)
            if map_trains:
                ceiling = max(ceiling, max(row["sourceRecordId"] for row in map_trains))
                if ceiling >= 0xfffffffe:
                    raise ValueError("Classic authored map train identities leave no room for runtime allocation")
            row = authored_profile(assets, route, map_id, route_kuid, identity, profile.session, profile.config,
                                   bundle, ceiling, semantics, contacts, profile_rules[profile.session], topology, separate,
                                   map_trc if map_trains else None)
            authored.append(row)
            dat_sha = row[1]["sourceSha256"]
            editors.append(dict(sourceIdentity=identity, bundle=bundle.relative_to(assets).as_posix(),
                                runtimeSessionId=profile.session, profileSha256=dat_sha))
            proof_profiles.append(dict(profileKuid=identity, session=profile.session, datSha256=dat_sha,
                name=scalar(profile.config, "username"), nativeProfile={name: digest(data) for name, data in source_profiles[profile.session].items()},
                **({"sourceProfileLinks": track.profile_links, "profileGraphSha256": topology["graphSha256"]}
                   if track is not None else {})))
        catalogues = authored_catalogues(route, map_id, authored)
        configs = Path(scratch) / "explicit-configs"
        configs.mkdir()
        build_catalogues(["--assets", str(assets), "--map", map_id, "--world-environment", str(options.environment),
                           "--configs", *(str(path) for path in options.config_source or [configs]),
                           *(argument for path in getattr(options, "fixed_track_source", ())
                             for argument in ("--fixed-track-source", str(path))),
                           "--authored-session-catalogues", *map(str, catalogues)])
        declaration = read(route / "route-catalogues.json")
        if declaration["pending"]:
            raise ValueError("Unresolved route catalogue bindings:\n" + json.dumps(declaration["pending"], indent=2))

        prefix = route.relative_to(assets).as_posix()
        descriptor = route / "surveyor-content.json"
        pins = [assets / "manifest.json", *sorted(path for path in route.rglob("*") if path.is_file())]
        write_json(descriptor, dict(schema="trainslabz-surveyor-content/1", mapId=map_id, user=route_key[0],
            profiles=editors, resources=f"{prefix}/surveyor/resources",
            sceneObs=f"{prefix}/native-source/route/mapfile.obs", sceneGround=f"{prefix}/native-source/route/mapfile.gnd",
            sceneTrack=f"{prefix}/native-source/route/mapfile.trk", mapping=f"{prefix}/source_scenery.json",
            assembly=f"{prefix}/scenery_assembly.json",
            files=[dict(path=path.relative_to(assets).as_posix(), sha256=sha(path)) for path in pins]))
        plan = home / "plan.json"
        write_json(plan, dict(schema="trainzlab-classic-playtest-input/1", assets="source", map=map_id, kuid=route_kuid,
            mapSha256=sha(route / "manifest.json"), cataloguesSha256=sha(route / "route-catalogues.json"), sidecars={},
            editorDescriptors={descriptor.relative_to(assets).as_posix(): sha(descriptor)},
            **({"kuidPackages": companions} if companions else {})))
        package = seal(plan, home / "scene")
        proof = dict(map=map_id, routeKuid=route_kuid)
        if separate:
            proof["profiles"] = proof_profiles
        else:
            single, = proof_profiles
            proof.update((key, single[key]) for key in ("profileKuid", "session", "datSha256"))
        proof["nativeMap"] = {name: digest(data) for name, data in route_bank.items()}
        for field in ("absentOriginalBanks", "derivedEditorBanks"):
            if field in coverage:
                proof[field] = coverage[field]
        if not separate:
            proof["nativeProfile"] = single["nativeProfile"]
        proof.update(boards=len(ground["sections"]), sourceLinks=len(links), sceneSha256=package["hash"], sceneFiles=package["files"])
        if not separate and "sourceProfileLinks" in single:
            proof.update((key, single[key]) for key in ("sourceProfileLinks", "profileGraphSha256"))
        write_json(home / "result.json", proof)
        home.rename(options.output)
        return read(options.output / "result.json")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("map_source", type=Path)
    parser.add_argument("profile_source", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--additional-profile", dest="additional_profiles", type=Path, action="append", default=[])
    parser.add_argument("--map-id", required=True)
    for name in ("assets", "environment", "track-materials"):
        parser.add_argument("--" + name, type=Path, required=True)
    for name in ("paint-source", "config-source", "vehicle-package", "scenery-source", "spline-package", "rule-provider",
                 "fixed-track-source"):
        parser.add_argument("--" + name, type=Path, action="append", default=[])
    try:
        result = prepare(parser.parse_args())
    except (OSError, ValueError, KeyError) as error:
        parser.exit(1, f"{error}\n")
    print(json.dumps(result, indent=2))


if __name__ == "__main__":
    main()
