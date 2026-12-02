"""Bind the exact prepared vehicle companions used by an authored Classic profile."""

import json
from pathlib import Path
from shutil import copyfile
from zipfile import BadZipFile, ZipFile

from import_local_kuid98 import reparse, safe_member
from pack_prepared_traincar98 import MIB, describe_vehicle
from prepare_route_authored_population98 import prepared_contacts
from stage_prepared_classic_playtest98 import sha


def _read_vehicle_package(path, scratch):
    """Check the portable index and materialize only named, verified members in scratch."""
    try:
        with ZipFile(path) as archive:
            entries = archive.infolist()
            indexed = {entry.filename.casefold(): entry for entry in entries}
            manifest_entry = indexed.get("package.json")
            if (manifest_entry is None or manifest_entry.filename != "package.json" or
                    not 0 < manifest_entry.file_size <= 4 * MIB or
                    len(entries) > 8193 or len(indexed) != len(entries) or
                    sum(entry.file_size for entry in entries) > 256 * MIB):
                raise ValueError("Invalid prepared vehicle package inventory")
            manifest = json.loads(archive.read(manifest_entry))
            rows = manifest["assets"]
            members = manifest["members"]
            if (manifest["schema"] != "trainzlab-prepared-kuid/1" or not isinstance(rows, list) or
                    not rows or not isinstance(members, dict) or
                    set(members) | {"package.json"} != {entry.filename for entry in entries}):
                raise ValueError("Prepared vehicle package members do not match its declared inventory")
            owners = {}
            for row in rows:
                key = tuple(row[name] for name in ("user", "content", "version"))
                owner = "vehicles/" + "-".join(map(str, key))
                if (row["kind"] != "traincar" or row["folder"] != owner or row.get("converted") != owner or
                        owner in owners or not all(type(part) is int for part in key)):
                    raise ValueError("Expected exact prepared traincar package owners")
                owners[owner] = key, row
            for name, evidence in members.items():
                relative = safe_member(name)
                parts = relative.parts
                owner = "/".join(parts[:2])
                entry = indexed[name.casefold()]
                if (owner not in owners or len(parts) < 3 or relative.as_posix() != name or
                        len(name) > 450 or entry.is_dir() or entry.flag_bits & 1 or
                        entry.file_size > 64 * MIB or entry.file_size != evidence["size"]):
                    raise ValueError(f"Invalid prepared vehicle member {name}")
                target = scratch.joinpath(*parts)
                target.parent.mkdir(parents=True, exist_ok=True)
                target.write_bytes(archive.read(entry))
                if sha(target) != evidence["sha256"]:
                    raise ValueError(f"Prepared vehicle member differs from its digest: {name}")
            contacts = {}
            for owner, (key, row) in owners.items():
                root = scratch / owner
                checked, _ = describe_vehicle(root)
                if checked["assets"] != [row] or any(
                        members[name] != evidence for name, evidence in checked["members"].items()):
                    raise ValueError(f"Prepared traincar differs from its portable description: {owner}")
                contacts[key] = prepared_contacts(root, key)
            return contacts
    except (BadZipFile, KeyError, TypeError, RuntimeError, NotImplementedError, ValueError, OSError) as error:
        raise ValueError(f"Invalid prepared vehicle package {path.name}: {error}") from error


def prepare_profile_vehicle_packages(profile, sources, assets, scratch):
    """Prepare selected raw rolling stock with the same converter as a standalone vehicle import."""
    if not sources:
        return []
    from check_vehicle_import98 import SuppliedVehicleSources
    from import_local_kuid98 import publish_traincar_package
    from prepare_powered_vehicle98 import prepare

    needed = {tuple(car["kuid"]) for train in profile["trains"] for car in train["vehicles"]}
    used = set()
    packages = []
    locator = SuppliedVehicleSources(sources)
    for key in sorted(needed & sources.keys()):
        leaf = '-'.join(map(str, key))
        work = scratch / ('vehicle-source-' + leaf)
        local = work / 'local'
        vehicle = local / 'vehicles' / leaf
        vehicle.parent.mkdir(parents=True)
        manifest = prepare([], key, vehicle, allow_passive=True, assets=assets,
                           source_records=sources, source_locator=locator)
        package = work / (leaf + '.tlkuid')
        descriptor, _ = describe_vehicle(vehicle)
        publish_traincar_package(descriptor, local, work, package, directory=False)
        used.update(tuple(owner['kuid']) for owner in manifest['sources'].values())
        packages.append(package)
    if unused := sources.keys() - used:
        names = ', '.join(f"{':'.join(map(str, key))} ({sources[key].kind})" for key in sorted(unused))
        raise ValueError(f'Raw assets are outside the authored train roster and its vehicle dependencies: {names}')
    return packages


def bind_profile_vehicles(profile, packages, home, scratch):
    """Return exact contact data, scene plan pins and the complete missing-provider report."""
    needed = {tuple(car["kuid"]) for train in profile["trains"] for car in train["vehicles"]}
    if not needed:
        return {}, {}, []
    found = {}
    companions = {}
    seen = set()
    for supplied in packages:
        source = Path(supplied)
        if (source.suffix.lower() != ".tlkuid" or not source.is_file() or reparse(source) or
                source.stat().st_size > 256 * MIB):
            raise ValueError(f"Expected a bounded prepared traincar .tlkuid: {source}")
        pin = sha(source)
        if pin in seen:
            continue
        seen.add(pin)
        stage = scratch / pin
        stage.mkdir()
        copied = stage / source.name
        copyfile(source, copied)
        if copied.stat().st_size > 256 * MIB or sha(copied) != pin:
            raise ValueError(f"Prepared traincar package changed while copying: {source}")
        contacts = _read_vehicle_package(copied, stage / "members")
        selected = needed & contacts.keys()
        if not selected:
            continue
        if contacts.keys() - needed:
            unused = sorted(":".join(map(str, key)) for key in contacts.keys() - needed)
            raise ValueError(f"Prepared traincar companion includes unreferenced owners: {', '.join(unused)}")
        if selected & found.keys():
            duplicate = sorted(":".join(map(str, key)) for key in selected & found.keys())
            raise ValueError(f"Conflicting prepared companions for exact profile KUIDs: {', '.join(duplicate)}")
        found.update((key, contacts[key]) for key in selected)
        relative = f"companions/{pin}.tlkuid"
        target = home / relative
        target.parent.mkdir(exist_ok=True)
        copied.replace(target)
        companions[relative] = pin
    missing = [":".join(map(str, key)) for key in sorted(needed - found.keys())]
    return found, companions, missing
