"""Attach source-backed Surveyor construction to an existing external spline scene."""

import argparse
from collections import defaultdict
from hashlib import sha256
import json
from pathlib import Path
import struct
from tempfile import TemporaryDirectory
from types import SimpleNamespace

from build_external_route_splines98 import exporter_key, track_members
from import_local_kuid98 import config_key, label, scan_cdp, write_json
from import_surveyor_splines98 import bridge_plan, float_field
from stage_prepared_classic_playtest98 import iter_members, link_route_member, member, pinned


def digest(data):
    return sha256(data).hexdigest()


def wire(kuid):
    content, packed = exporter_key(kuid)
    return f"{packed}:{content}"


def source_construction(source):
    config, raw = source.config, source.config_bytes
    if source.kind == "bridge":
        original = bridge_plan(SimpleNamespace(config=config, config_raw=raw))
        carried = label(config_key(config["bridgetrack"])) if isinstance(config.get("bridgetrack"), dict) else None
        if original["carried"] and carried is None:
            author, identity = map(int, original["carried"].split(":"))
            carried = label((author, identity, 127 if author < 0 else 0))
        directions = float_field(raw, "trackdirections")
        offsets = float_field(raw, "trackoffsets")
        effective = [i < len(directions) and directions[i] > 0 for i, offset in enumerate(offsets) if offset != 0]
        return carried if original["offsetBits"] else None, original["offsetBits"], effective if directions else []
    if source.kind != "track" or "bridgetrack" in config or "trackoffsets" in config:
        raise ValueError(f"Unknown bridge construction input: {label(source.key)}")
    attached = config.get("attached-splines", {})
    if not attached:
        if config.get("istrack") != [0]:
            raise ValueError(f"Mesh-only bridge source is not decorative: {label(source.key)}")
        return None, [], []
    rows = []
    for i in range(len(attached)):
        lane = attached[str(i)]
        if set(lane) != {"lateral-offset", "visual-only", "spline-kuid", "use-same-direction"} or lane["visual-only"] != [0]:
            raise ValueError(f"Unsupported attached lane: {label(source.key)}")
        same, = lane["use-same-direction"]
        offset, = lane["lateral-offset"]
        if same not in (0, 1):
            raise ValueError("Invalid attached lane direction")
        rows.append((label(config_key(lane["spline-kuid"])), struct.unpack("<I", struct.pack("<f", offset))[0], bool(same)))
    carried, = {row[0] for row in rows}
    return carried, [row[1] for row in rows], [row[2] for row in rows]


def prepare(map_directory, audit_path, output):
    raw = (map_directory / "authored_route.trk").read_bytes()
    track_digest = digest(raw)
    manifest = json.loads((map_directory / "manifest.json").read_bytes())
    route = manifest["sourceRoute"]
    if isinstance(route, dict):
        route = route["kuid"]
    spec_bytes = (map_directory / "source_bridge_specs.json").read_bytes()
    specs = json.loads(spec_bytes)
    audit = json.loads(audit_path.read_bytes())
    if (manifest["externalBridgeSpecs98"]["manifestSha256"] != digest(spec_bytes) or
            list(specs["routes"].values()) != [track_digest] or audit["route"] != route or
            audit.get("canonicalTrackSha256", audit["trackSha256"]) != track_digest):
        raise ValueError("Bridge catalogue and source audit must own the same exact route")
    links, children = track_members(raw)
    archives = defaultdict(list)
    for key, spec in specs["specs"].items():
        current = audit["styles"][spec["wireKuid"]]
        if key != wire(spec["wireKuid"]) or spec["bindingKuid"] != current["bindingKuid"]:
            raise ValueError(f"Bridge source binding changed: {key}")
        archives[Path(current["source"])].append((spec, current))
    covered = set()
    for archive, rows in archives.items():
        failures = []
        expected = {row["bindingKuid"] for row, _ in rows}
        exact = defaultdict(list)
        for source in scan_cdp(archive, failures):
            if label(source.key) in expected:
                exact[label(source.key)].append(source)
        if failures or set(exact) != expected:
            raise ValueError(f"Could not verify approved source archive: {archive}, {failures}")
        for spec, current in rows:
            source, = exact[spec["bindingKuid"]]
            if source.config != current["config"] or digest(source.config_bytes) != spec["sourceSha256"]:
                raise ValueError(f"Original asset config changed: {spec['bindingKuid']}")
            carried, offsets, directions = source_construction(source)
            if carried and carried not in audit["styles"]:
                raise ValueError(f"Unprepared authored carried asset: {carried}")
            spec["construction"] = dict(carriedWire=wire(carried) if carried else None, offsetBits=offsets,
                                        directions=directions)
            covered.add(spec["wireKuid"])
    if covered != {links[identity][1] for identity in children}:
        raise ValueError("Prepared bridge construction set differs from the saved native bridge owners")

    map_id, = specs["routes"]
    if manifest["id"] != map_id or map_directory.name != map_id:
        raise ValueError("Bridge catalogue and map directory identities differ")
    route_manifest = f"maps/{map_id}/manifest.json"
    previous_manifest = digest((map_directory / "manifest.json").read_bytes())
    descriptors = {}
    for path in sorted((map_directory / "surveyor").glob("*.json")):
        document = json.loads(path.read_bytes())
        pins = [pin for pin in document.get("files", []) if isinstance(pin, dict) and pin.get("path") == route_manifest]
        if not pins:
            continue
        pin, = pins
        if document["mapId"] != map_id or pin["sha256"] != previous_manifest:
            raise ValueError(f"Existing editor pins differ for {path.name}")
        descriptors[path.name] = (document, pin)

    output.mkdir(parents=True)
    write_json(output / "source_bridge_specs.json", specs)
    bridge_digest = digest((output / "source_bridge_specs.json").read_bytes())
    manifest["externalBridgeSpecs98"]["manifestSha256"] = bridge_digest
    write_json(output / "manifest.json", manifest)
    manifest_digest = digest((output / "manifest.json").read_bytes())
    free_drive = map_directory / "classic-free-drive.json"
    if free_drive.is_file():
        marker = json.loads(free_drive.read_bytes())
        if (marker["schema"] != "trainzlab-classic-free-drive/1" or marker["map"] != map_id or
                marker["routeKuid"] != route or marker["manifestSha256"] != previous_manifest or
                marker["cataloguesSha256"] != digest((map_directory / "route-catalogues.json").read_bytes())):
            raise ValueError("Existing Free Drive marker differs from the route plan")
        marker["manifestSha256"] = manifest_digest
        write_json(output / free_drive.name, marker)
    if descriptors:
        (output / "surveyor").mkdir()
    for name, (document, pin) in descriptors.items():
        pin["sha256"] = manifest_digest
        write_json(output / "surveyor" / name, document)
    write_json(output / "spline-authoring-receipt.json", {
        "routeKuid": route, "trackSha256": track_digest, "bridgeSpecsSha256": bridge_digest,
        "previousMapManifestSha256": previous_manifest, "mapManifestSha256": manifest_digest,
        "editorDescriptors": {name: digest((output / "surveyor" / name).read_bytes()) for name in descriptors},
        "sourceAuditSha256": digest(audit_path.read_bytes()), "bridgeStyles": sorted(covered),
        "savedBridgeActors": len(children),
    })


def stage_plan(map_directory, delta, plan_path, output):
    plan_path = plan_path.resolve(strict=True)
    plan = json.loads(plan_path.read_bytes())
    assets = (plan_path.parent / plan["assets"]).resolve(strict=True)
    map_path = Path("maps") / plan["map"]
    if plan["schema"] != "trainzlab-classic-playtest-input/1" or assets / map_path != map_directory.resolve(strict=True):
        raise ValueError("The requested scene plan and source map differ")
    original_manifest = member(assets, (map_path / "manifest.json").as_posix())
    pinned(original_manifest, plan["mapSha256"])
    route_catalogues = member(assets, (map_path / "route-catalogues.json").as_posix())
    pinned(route_catalogues, plan["cataloguesSha256"])
    replacements = {
        map_path / relative: source for relative, source in iter_members(delta)
        if relative.name != "spline-authoring-receipt.json"
    }
    track = member(assets, (map_path / "authored_route.trk").as_posix())
    receipt = json.loads((delta / "spline-authoring-receipt.json").read_bytes())
    pinned(track, receipt["trackSha256"])
    if receipt["previousMapManifestSha256"] != plan["mapSha256"] or receipt["routeKuid"] != plan["kuid"]:
        raise ValueError("The prepared construction belongs to another scene plan")
    paths = {map_path / relative: source for relative, source in iter_members(assets / map_path)}
    for declarations in (plan["sidecars"], plan.get("editorDescriptors", {}),
                         json.loads(route_catalogues.read_bytes()).get("playtestSources", {})):
        for relative, expected in declarations.items():
            source = member(assets, relative)
            pinned(source, expected)
            paths[Path(relative)] = source
    paths[Path("manifest.json")] = member(assets, "manifest.json")
    paths.update(replacements)
    plan["mapSha256"] = receipt["mapManifestSha256"]
    for relative, expected in receipt["editorDescriptors"].items():
        key = (map_path / "surveyor" / relative).as_posix()
        if key in plan.get("editorDescriptors", {}):
            plan["editorDescriptors"][key] = expected
    plan["assets"] = "TrainzResources"
    plan["kuidPackages"] = {str((plan_path.parent / path).resolve(strict=True)): digest
                            for path, digest in plan.get("kuidPackages", {}).items()}
    parent = output.parent.resolve(strict=True)
    if output.exists():
        raise FileExistsError(output)
    with TemporaryDirectory(dir=parent, prefix=".route-spline-plan-") as temporary:
        pending = Path(temporary) / "scene"
        for relative, source in paths.items():
            target = pending / "TrainzResources" / relative
            target.parent.mkdir(parents=True, exist_ok=True)
            link_route_member(source, target)
        write_json(pending / "playtest-input.json", plan)
        pending.rename(output)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("map_directory", type=Path)
    parser.add_argument("source_audit", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--scene-plan", type=Path, nargs=2, metavar=("INPUT_PLAN", "OUTPUT_DIRECTORY"))
    args = parser.parse_args()
    prepare(args.map_directory, args.source_audit, args.output)
    if args.scene_plan:
        stage_plan(args.map_directory, args.output, *args.scene_plan)
