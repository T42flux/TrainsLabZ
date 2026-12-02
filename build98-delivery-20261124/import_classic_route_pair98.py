"""Discover and queue one exact Classic map and its authored profiles."""

from contextlib import ExitStack, redirect_stdout
from hashlib import sha256
import json
from pathlib import Path
import re
import shutil
import sys
from tempfile import TemporaryDirectory
from types import SimpleNamespace
from zipfile import ZIP_DEFLATED, ZipFile, ZipInfo

from import_local_kuid98 import (
    MIB, checked_key, config_key, data_root, file_sha256, label, lock_store, reparse, rights_restricted,
    conversion_kind, scan_inputs,
)
from classic_world_environment98 import derive_environment
from prepare_classic_route_pair98 import distinct_profile_families, prepare, write_json
from prepare_legacy_route_import98 import source_members
from stage_prepared_classic_playtest98 import member


SCENE_SCHEMA = "trainzlab-prepared-runtime-scene/1"
MAP_ID = re.compile(r"[a-z0-9][a-z0-9-]{0,78}")


def registered_route(assets, map_id, route_key):
    if (assets / "maps" / map_id).is_dir():
        return map_id
    registry = json.loads((assets / "manifest.json").read_bytes())
    for row in registry["maps"]:
        if row["id"].casefold() == map_id:
            return row["id"]
        config = json.loads(member(assets, row["path"]).read_bytes())
        authored = config.get("sourceRoute")
        identity = authored.get("kuid") if isinstance(authored, dict) else authored
        if not isinstance(identity, str):
            continue
        try:
            if re.fullmatch(r"-?[0-9]+:[0-9]+:[0-9]+", identity):
                key = checked_key(*map(int, identity.split(":")))
            else:
                key = config_key(identity)
        except ValueError:
            continue
        if key == route_key:
            return row["id"]
    return None


def source_pair(paths, scope, *, skip_directory):
    faults = []
    inputs = list(scan_inputs(paths, scope, faults, archive_limit=256 * MIB, skip_directory=skip_directory))
    if faults:
        raise ValueError("Classic route source is incomplete:\n" + "\n".join(
            f"{row['source']}: {row['reason']}" for row in faults))
    maps = [source for source in inputs if source.kind == "map"]
    profiles = [source for source in inputs if source.kind == "profile"]
    if len(maps) != 1 or not profiles:
        raise ValueError(f"Select exactly one Classic map and at least one authored profile. Found {len(maps)} map(s) "
                         f"and {len(profiles)} profile(s).")
    route = maps[0]
    for profile in profiles:
        if route.key == profile.key or config_key(profile.config.get("map-kuid")) != route.key:
            raise ValueError(f"Profile {label(profile.key)} must link to the exact selected map revision {label(route.key)}")
    unsupported = [f"{label(source.key)} ({source.kind})" for source in inputs if source.archive_path is not None]
    if unsupported:
        raise ValueError("Select loose Classic owners or CDP/CDP2 for the map, profile and their dependencies: " +
                         ", ".join(unsupported))
    keys = set()
    for source in inputs:
        if (source.key in keys or rights_restricted(source.config) or
                source.kind in ("map", "profile", "groundtexture") and not (source.config_member or '').casefold().endswith("config.chump")):
            raise ValueError(f"Expected a unique supported Classic config for {label(source.key)}")
        keys.add(source.key)
    distinct_profile_families(profile.key for profile in profiles)
    return route, sorted(profiles, key=lambda profile: profile.key), [
        source for source in inputs if source.kind not in ("map", "profile")]


def require_directory(path):
    if path.is_symlink() or (path.exists() and (reparse(path) or not path.is_dir())):
        raise ValueError(f"Expected an ordinary directory at {path}")


def scene_receipt(folder):
    require_directory(folder)
    path = folder / "scene.json"
    if not path.is_file() or reparse(path) or path.stat().st_size > 8 * MIB:
        return None
    document = json.loads(path.read_bytes())
    return document if isinstance(document, dict) and document.get("schema") == SCENE_SCHEMA else None


def queue_folders(inbox):
    for container in (inbox, inbox.parent):
        for folder in container.iterdir():
            if folder != inbox and not folder.name.startswith(".") and folder.is_dir() and not reparse(folder):
                yield folder
    selectors = inbox / ".active"
    require_directory(selectors)
    if selectors.is_dir():
        queued = inbox / ".queued"
        require_directory(queued)
        for selector in selectors.iterdir():
            if MAP_ID.fullmatch(selector.name) and selector.is_file() and not reparse(selector) and selector.stat().st_size == 64:
                digest = selector.read_bytes()
                if re.fullmatch(rb"[0-9a-f]{64}", digest):
                    yield queued / digest.decode("ascii")


def publish_folder(source, target, receipt):
    if target.exists() or target.is_symlink():
        raise ValueError(f"Choose a new prepared scene folder. Destination already exists: {target}")
    with TemporaryDirectory(prefix=".route-publication-", dir=target.parent) as scratch:
        pending = Path(scratch) / "scene"
        shutil.copytree(source, pending)
        for relative, digest in receipt["files"].items():
            if file_sha256(member(pending, relative)) != digest:
                raise ValueError(f"Copied scene member differs from its receipt: {relative}")
        if file_sha256(pending / "scene.json") != file_sha256(source / "scene.json"):
            raise ValueError("Copied scene receipt differs")
        pending.rename(target)


def publish_archive(source, target, receipt):
    if target.exists() or target.is_symlink():
        raise ValueError(f"Choose a new prepared ZIP destination. Destination already exists: {target}")
    members = {"scene.json": file_sha256(source / "scene.json"), **receipt["files"]}
    if (len(members) > 25_001 or len({name.casefold() for name in members}) != len(members) or
            any(name.casefold() == "scene.json" for name in receipt["files"])):
        raise ValueError("The prepared scene ZIP has too many members or ambiguous names")
    paths = {name: member(source, name) for name in members}
    if sum(path.stat().st_size for path in paths.values()) > 2048 * MIB:
        raise ValueError("The prepared scene ZIP exceeds the expanded-byte limit")
    with TemporaryDirectory(prefix=".route-publication-", dir=target.parent) as scratch:
        pending = Path(scratch) / "scene.zip"
        with ZipFile(pending, "w", compression=ZIP_DEFLATED) as archive:
            for name, path in paths.items():
                entry = ZipInfo(name)
                entry.compress_type = ZIP_DEFLATED
                entry.file_size = path.stat().st_size
                with path.open("rb") as original, archive.open(entry, "w") as output:
                    shutil.copyfileobj(original, output, length=MIB)
        if pending.stat().st_size > 256 * MIB:
            raise ValueError("The prepared scene ZIP exceeds the import archive limit")
        with ZipFile(pending, "r") as archive:
            if archive.namelist() != list(members):
                raise ValueError("The prepared scene ZIP differs from its declared member set")
            for name, expected in members.items():
                digest = sha256()
                with archive.open(name) as decoded:
                    for block in iter(lambda: decoded.read(MIB), b""):
                        digest.update(block)
                if digest.hexdigest() != expected:
                    raise ValueError(f"ZIP member differs from its receipt: {name}")
        if target.exists() or target.is_symlink():
            raise ValueError(f"The prepared ZIP destination already exists: {target}")
        pending.rename(target)


def queue(scene, state, receipt, scene_hash):
    user_data = data_root(state)
    inbox = user_data / "editing/kuid-inbox/prepared-scenes"
    for path in (user_data, user_data / "editing", inbox.parent, inbox):
        require_directory(path)
    inbox.mkdir(parents=True, exist_ok=True)
    lock = inbox / "import.lock"
    if lock.is_symlink() or (lock.exists() and (reparse(lock) or not lock.is_file())):
        raise ValueError(f"Unsafe route import lock: {lock}")
    with lock_store(inbox):
        identical = None
        for folder in queue_folders(inbox):
            try:
                installed = scene_receipt(folder)
            except (ValueError, OSError):
                continue  # Startup separately reports corrupt, unrelated drops.
            if not installed or (installed.get("map") != receipt["map"] and
                                 installed.get("routeKuid") != receipt["routeKuid"]):
                continue
            if file_sha256(folder / "scene.json") != scene_hash:
                raise ValueError(f"A different scene for this map ID or route KUID is already in the inbox: {folder}")
            for relative, digest in receipt["files"].items():
                if file_sha256(member(folder, relative)) != digest:
                    raise ValueError(f"The existing scene has changed at {relative}")
            identical = folder
        if identical is not None:
            pending = inbox / ".withdrawals" / f"{receipt['map']}.{scene_hash}"
            if pending.exists():
                raise ValueError("This exact route is pending removal. Restart before re-importing it.")
            return identical, "already-queued"
        target = inbox / receipt["map"]
        publish_folder(scene, target, receipt)
        return target, "queued-for-restart"


def import_pair(paths, state, assets, environment, track_materials, destination, *, archive=False, vehicle_package=(),
                spline_package=(), rule_provider=()):
    document = json.loads(environment.read_bytes()) if environment is not None else None
    map_id = document.get("map") if isinstance(document, dict) else None
    if environment is not None and (not isinstance(map_id, str) or not MAP_ID.fullmatch(map_id)):
        raise ValueError("The route environment must name a valid map ID")
    with TemporaryDirectory(prefix="classic-route-pair-") as temp, ExitStack() as scope:
        root = Path(temp)
        route, profiles, providers = source_pair(paths, scope, skip_directory=data_root(state).absolute())
        if map_id is None:
            map_id = "classic-kuid-" + label(route.key).replace(":", "-")
        if registered := registered_route(assets, map_id, route.key):
            raise ValueError(f"Route {registered} is already registered in the supplied TrainzResources. "
                             "A paired scene needs its own route ID and KUID.")
        map_folder = root / "map"
        route.extract(map_folder)
        profile_folders = []
        for index, profile in enumerate(profiles):
            folder = root / ("profile" if len(profiles) == 1 else f"profile-{index}")
            profile.extract(folder)
            profile_folders.append(folder)
        if environment is None:
            try:
                ground = source_members(map_folder)["mapfile.gnd"]
                document = derive_environment(map_folder, map_id, ground_path=ground)
            except ValueError as error:
                raise ValueError(f"Cannot derive the route environment: {error}. Supply --route-environment with "
                                 "the authored latitude and lighting rows for this map.") from error
            environment = root / "world-environment.json"
            write_json(environment, document)
        paint_folders, water_sources, vehicle_sources, profile_scenery, spline_sources = [], set(), {}, {}, {}
        fixed_track_sources = set()
        for source in providers:
            if source.kind == "fixedtrack":
                fixed_track_sources.add(Path(source.origin))
                continue
            if source.kind == "track":
                spline_sources[source.key] = source
                continue
            if source.kind == "water2":
                water_sources.add(Path(source.origin))
                continue
            if conversion_kind(source) == "scenery":
                profile_scenery[source.key] = source
                continue
            if source.kind != "groundtexture":
                vehicle_sources[source.key] = source
                continue
            folder = root / ("paint-" + label(source.key).replace(":", "-"))
            source.extract(folder)
            paint_folders.append(folder)
        output = root / "prepared"
        options = SimpleNamespace(map_source=map_folder, profile_source=profile_folders[0],
                                  additional_profiles=profile_folders[1:], output=output,
                                  map_id=map_id, assets=assets, environment=environment,
                                  track_materials=track_materials, paint_source=paint_folders,
                                  config_source=sorted(water_sources), vehicle_package=vehicle_package,
                                  vehicle_sources=vehicle_sources, profile_scenery_sources=profile_scenery,
                                  spline_sources=spline_sources, spline_package=spline_package, rule_provider=rule_provider,
                                  fixed_track_source=sorted(fixed_track_sources))
        with redirect_stdout(sys.stderr):
            proof = prepare(options)
        scene = output / "scene"
        receipt = scene_receipt(scene)
        if receipt is None or file_sha256(scene / "scene.json") != proof["sceneSha256"]:
            raise ValueError("The route preparation did not produce the verified scene receipt")
        if destination is None:
            target, status = queue(scene, state, receipt, proof["sceneSha256"])
        else:
            if archive:
                publish_archive(scene, destination, receipt)
            else:
                publish_folder(scene, destination, receipt)
            target, status = destination, "prepared"
    profile_rows = (dict(authoredProfile=proof["profileKuid"], authoredProfileName=profiles[0].name)
                    if len(profiles) == 1 else dict(authoredProfiles=[
                        dict(kuid=row["profileKuid"], name=row["name"], session=row["session"], profileSha256=row["datSha256"])
                        for row in proof["profiles"]]))
    return dict(kind="route-scene", name=route.name, kuid=proof["routeKuid"], map=map_id, **profile_rows, status=status,
                sceneSha256=proof["sceneSha256"], path=str(target))
