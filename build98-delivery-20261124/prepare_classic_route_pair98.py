"""Prepare a loose Classic map and its exact authored profile for portable admission."""

import argparse
from collections import Counter
from dataclasses import replace
from decimal import Decimal, InvalidOperation
import json
from pathlib import Path
import re
import struct
from tempfile import TemporaryDirectory
from types import SimpleNamespace

from audit_trainz22_route_sources98 import restricted
from bind_classic_profile_rules98 import bind_rules
from build_external_route_splines98 import export_geometry, track_members
from classic_route_bridge_lanes98 import bind_bridge_lanes, verify_bridge_projection, wire_key
from build_route_catalogues98 import main as build_catalogues
from import_local_kuid98 import config_key, label, read_config, reparse, scalar, scan_cdp, scan_folder
from normalize_local_route_track98 import normalize_track
from plan_official_route_bindings98 import actor_records
from prepare_classic_route_ground98 import prepare as prepare_terrain
from classic_route_water98 import has_water_header, prepare_water
from prepare_external_route_geometry98 import native_inputs
from prepare_external_route_ground98 import installed_ground, prepare as prepare_paint
from prepare_fresh_session_bundles98 import digest, encoded
from prepare_legacy_route_import98 import MAX_BUILD, source_members, train_usage
from prepare_classic_profile_vehicle_inputs98 import bind_profile_vehicles, prepare_profile_vehicle_packages
from prepare_route_authored_population98 import prepare_population
from prepare_runtime_scene_package98 import prepare as seal
from stage_prepared_classic_playtest98 import sha
from native_session import decode_session, profile_packets
from source_semantics62 import session_inventory
from spline_semantics import validate_trk

SPLINE_FILES = dict(rail="track", road="roads", fence="fences", wire="wires", trees="trees", other="other")
PROFILE_FILES = ("config.chump", "profile.dat", "profile.obs", "profile.trk", "profile.lyr", "profile.rlr")
ROUTE_EDITOR_FILES = ("config.chump", "mapfile.bmk", "mapfile.lyr", "mapfile.rlr", "mapfile.trc")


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
    if reason := restricted(config):
        raise ValueError(f"Source {label(key)} is rights-restricted: {reason}")
    return config, key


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
            if source.kind != "groundtexture" or restricted(source.config) or key in providers:
                raise ValueError(f"Ambiguous, restricted or non-ground source for {key}")
            providers[key] = replace(source, origin=path.name), input_sha
    if faults:
        raise ValueError("Invalid local paint source:\n" + "\n".join(map(str, faults)))
    return providers


def spline_roles(assets, links):
    layers = ("catalog", "catalog/surveyor-splines98")
    registered = {name: read(assets / name / "spline_assets.json") for name in layers}
    roles, missing = {}, []
    for key, count in sorted(Counter(key for _, key in links.values()).items()):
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
    packets = list(profile_packets(raw, 6))
    clock_start, clock_end = packets[-1]
    if len(raw) - clock_end != clock_end - clock_start or raw[clock_start:clock_end] != raw[clock_end:]:
        raise ValueError("Profile does not retain the matching native clock suffix")
    native = decode_session(path / "profile.dat", include_evidence=True, require_editor_trailer=True)
    semantics = session_inventory(path)
    return native, semantics


def source_identity_ceiling(frames, route_obs, profile_dat, profile, semantics):
    track = max((frame[2] for frame in frames), default=0)
    route_actors = max((row[0] for row in actor_records(route_obs)), default=0)
    profile_actors = max((row["recordId"] for row in semantics["objects"]), default=0)
    profile_rules = max((row["recordId"] for row in semantics["rules"]), default=0)
    managers = max((struct.unpack_from("<I", profile_dat, train["sourceTrainOffset"] - 4)[0]
                    for train in profile["trains"]), default=0)
    # Prepared profile metadata stores the largest source ID. The runtime
    # allocator starts at the next ID and persists that exclusive cursor.
    ceiling = max(track, route_actors, profile_actors, profile_rules, managers)
    if ceiling >= 0xfffffffe:
        raise ValueError("Classic authored source identities leave no room for runtime allocation")
    return ceiling


def authored_banks(assets, route, map_id, route_key, profile_key, profile_id, config, bundle, ceiling, semantics,
                   contacts, bound_rules):
    prefix = f"maps/{map_id}/authored"
    title, description = scalar(config, "username"), scalar(config, "description", "")
    descriptors, programs, native_programs, categories = bound_rules
    count = len(descriptors)
    native_count = sum("blockedProgramKey" in row for row in descriptors)
    dat = bundle / "session/profile.dat"
    source_sha = sha(dat)
    placement, inputs, train_count, vehicle_count = prepare_population(
        route, map_id, dat, profile_key, semantics, contacts.__getitem__)
    parts = {}

    def emit(name, data):
        path = f"{prefix}/{name}"
        (assets / path).write_bytes(data)
        parts[path] = digest(data)
        return path

    (assets / prefix).mkdir()
    place, initial = emit("placement.json", placement), emit("vehicle-inputs.json", inputs)
    inventory = emit("inventory.json", encoded(dict(schema="original-authored-sessions/1", routes={
        map_id: dict(defaultSession=profile_id, sessions=[dict(id=profile_id, kuid=profile_key, name=title,
            description=description, trainCount=train_count, vehicleCount=vehicle_count, ruleCount=count,
            unresolvedRules=0, tutorial=False)])})))
    placements = emit("placements.json", encoded(dict(schema="original-authored-session-placements/1", profiles=[
        dict(mapId=map_id, id=profile_id, kuid=profile_key, sourceSha256=source_sha, identityCeiling=ceiling,
             placementPath=place, placementSha256=parts[place], inputsPath=initial, inputsSha256=parts[initial],
             trains=train_count, vehicles=vehicle_count)])))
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
    compiled = dict(schema="avd-m5-compiled-sessions/1", sessions=[entry], programs=programs, blockedPrograms=native_programs,
        coverage=dict(catalogSchema="original-authored-sessions/1", ok=True, sessionCount=1, ruleCount=count,
                      compiledRules=count-native_count, blockedRules=native_count))
    compiled["contentSha256"] = digest(encoded(compiled))
    programs = emit("programs.json", encoded(compiled))
    return [assets / path for path in (inventory, placements, programs)], source_sha


def prepare(options):
    if options.output.exists() or not options.output.parent.is_dir():
        raise ValueError("Choose a new output directory beneath an existing parent")
    if not re.fullmatch(r"[a-z0-9][a-z0-9-]{0,79}", options.map_id):
        raise ValueError("Map ID must contain lowercase ASCII letters, digits or hyphens")
    if any(reparse(root) or not root.is_dir() for root in (options.map_source, options.profile_source)):
        raise ValueError("Map and profile inputs must be original loose folders")
    map_members = source_members(options.map_source)
    route_bank = {name: exact_member(options.map_source, member.name) for name, member in sorted(map_members.items())}
    if missing := set(ROUTE_EDITOR_FILES) - route_bank.keys():
        raise ValueError("Missing native editor map members: " + ", ".join(sorted(missing)))
    extra_profile = sorted(member.name for member in options.profile_source.iterdir()
                           if member.name.casefold().startswith(("profile.", "profile_")) and
                           member.name.casefold() not in PROFILE_FILES)
    if extra_profile:
        raise ValueError("Unsupported native profile banks: " + ", ".join(extra_profile))
    session_bank = {name: exact_member(options.profile_source, name) for name in PROFILE_FILES}
    route_config, route_key = config_identity(route_bank, "map")
    profile_config, profile_key = config_identity(session_bank, "profile")
    if route_key == profile_key or config_key(profile_config["map-kuid"]) != route_key:
        raise ValueError("Profile must have its own identity and link to this exact map revision")
    stock = options.assets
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
    profile_id = "-".join(map(str, profile_key[:2]))
    route_kuid, profile_kuid = label(route_key), label(profile_key)
    with TemporaryDirectory(dir=options.output.parent, prefix=".classic-route-pair-") as scratch:
        home = Path(scratch) / "prepared"
        assets = home / "source"
        route = assets / "maps" / map_id
        sources = route / "native-source/route"
        bundle = route / "surveyor/bundles" / profile_id
        for path, bank in ((sources, route_bank), (bundle / "route", route_bank), (bundle / "session", session_bank)):
            path.mkdir(parents=True)
            for name, data in bank.items():
                (path / name).write_bytes(data)
        (assets / "manifest.json").write_bytes(stock_registry)
        native = {}
        for descriptor, data in native_inputs(sources):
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
        roles, missing_splines = spline_roles(stock, links)
        installed_paint = installed_ground(stock)
        needed_paint = ground["paintResources"].keys() - installed_paint.keys()
        paint = local_paint(options.paint_source, needed_paint)
        profile, semantics = profile_inputs(bundle / "session")
        gaps = {}
        if missing_splines:
            gaps["missing spline catalogue KUIDs"] = missing_splines
        if missing := needed_paint - paint.keys():
            gaps["missing exact groundtexture KUIDs"] = sorted(missing)
        bridge_lanes, bridge_specs = {}, {}
        if bridges and not missing_splines:
            try:
                bridge_lanes, bridge_specs = bind_bridge_lanes(stock, raw, links, bridges, roles)
            except (OSError, ValueError, KeyError) as error:
                gaps["source bridge lane owners"] = str(error)
        if trains := train_usage(route_bank["mapfile.trc"], {handle: key for handle, (_, key) in links.items()}):
            gaps["map train owners need domain-specific preparation"] = trains
        vehicle_packages = list(getattr(options, "vehicle_package", ()))
        vehicle_packages.extend(prepare_profile_vehicle_packages(
            profile, getattr(options, "vehicle_sources", {}), stock, Path(scratch)))
        contacts, companions, missing_vehicles = bind_profile_vehicles(profile, vehicle_packages, home, Path(scratch))
        if missing_vehicles:
            gaps["missing exact prepared profile traincar KUIDs"] = missing_vehicles
        try:
            bound_rules = bind_rules(stock, semantics)
        except ValueError as error:
            gaps["profile rules"] = str(error)
        if semantics["objects"]:
            gaps["profile-local object membership needs prepared bindings"] = sorted({
                row["kuid"] for row in semantics["objects"]})
        _, profile_track_counts = normalize_track(session_bank["profile.trk"])
        if profile_track_counts["links"] or profile_track_counts["knots"]:
            gaps["profile-local track requires prepared graph bindings"] = profile_track_counts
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
                      receipt_name="classic_ground.json", exact_sources=paint)
        (route / "consists.bin").write_bytes(b"TLCP\x02\0\0\0" + bytes(12))
        write_json(route / "import_coverage.json", dict(sourceHashes={name: digest(data) for name, data in route_bank.items()}))
        write_json(route / "manifest.json", dict(id=map_id, name=scalar(route_config, "username"),
            sourceRoute=dict(kuid=route_kuid, revision=route_key[2], config="native-source/route"), routePreparationOnly98=True,
            terrain="terrain.bin", track="track.bin", scenery="scenery.bin", consists="consists.bin", bridges2="bridges2.bin",
            linkHandles="link_handles.json", connectorPolicy="explicit", splineIdentityModel="record-prefix",
            linkVerdicts=[], trackMaterials=style_materials, **({"water": water} if water else {}), **bridge_manifest, **other_spline_members,
            splineClasses={key: dict(file=stem + ".bin", stylesFile=stem + "_styles.bin") for key, stem in SPLINE_FILES.items()},
            externalGroundCatalogue98=dict(manifestSha256=sha(paint_dir / "manifest.json"),
                                           sourceGndSha256=digest(route_bank["mapfile.gnd"]))))
        _, frames = validate_trk(raw)
        ceiling = source_identity_ceiling(frames, route_bank["mapfile.obs"], session_bank["profile.dat"],
                                          profile, semantics)
        catalogues, dat_sha = authored_banks(assets, route, map_id, route_kuid, profile_kuid, profile_id,
                                             profile_config, bundle, ceiling, semantics,
                                             contacts, bound_rules)
        configs = Path(scratch) / "explicit-configs"
        configs.mkdir()
        build_catalogues(["--assets", str(assets), "--map", map_id, "--world-environment", str(options.environment),
                           "--configs", *(str(path) for path in options.config_source or [configs]),
                           "--authored-session-catalogues", *map(str, catalogues)])
        declaration = read(route / "route-catalogues.json")
        if declaration["pending"]:
            raise ValueError("Unresolved route catalogue bindings:\n" + json.dumps(declaration["pending"], indent=2))

        prefix = route.relative_to(assets).as_posix()
        descriptor = route / "surveyor-content.json"
        pins = [assets / "manifest.json", *sorted(path for path in route.rglob("*") if path.is_file())]
        write_json(descriptor, dict(schema="trainslabz-surveyor-content/1", mapId=map_id, user=route_key[0],
            profiles=[dict(sourceIdentity=profile_kuid, bundle=bundle.relative_to(assets).as_posix(),
                           runtimeSessionId=profile_id, profileSha256=dat_sha)], resources=f"{prefix}/surveyor/resources",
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
        write_json(home / "result.json", dict(map=map_id, routeKuid=route_kuid, profileKuid=profile_kuid, session=profile_id,
            datSha256=dat_sha, nativeMap={name: digest(data) for name, data in route_bank.items()},
            nativeProfile={name: digest(data) for name, data in session_bank.items()}, boards=len(ground["sections"]),
            sourceLinks=len(links), sceneSha256=package["hash"], sceneFiles=package["files"]))
        home.rename(options.output)
        return read(options.output / "result.json")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("map_source", type=Path)
    parser.add_argument("profile_source", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--map-id", required=True)
    for name in ("assets", "environment", "track-materials"):
        parser.add_argument("--" + name, type=Path, required=True)
    for name in ("paint-source", "config-source", "vehicle-package"):
        parser.add_argument("--" + name, type=Path, action="append", default=[])
    try:
        result = prepare(parser.parse_args())
    except (OSError, ValueError, KeyError) as error:
        parser.exit(1, f"{error}\n")
    print(json.dumps(result, indent=2))


if __name__ == "__main__":
    main()
