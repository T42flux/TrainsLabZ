"""Prepare a checked copy of a Classic scene plan with new exact placements."""

import argparse
from hashlib import sha256
import json
import os
from pathlib import Path
import struct

from build_route_catalogues98 import DEFAULT_CONFIGS, actor_rows, compact_bytes, packed_kuid, resolve_configs
from build57_attachments import read_tlsp
from classic_external_scenery98 import KIND as EXTERNAL_KIND, RELATIVE as EXTERNAL_DECLARATION, prepare_external_scene
from classic_installed_trackside98 import append_passive_trackside
from prepare_classic_scene_models98 import ASSEMBLY, ATTACHMENTS, PLACEMENTS, SOURCE, prepare_static_scene, shift_placement_indices
from stage_prepared_classic_playtest98 import iter_members, link_route_member, member, pinned, read


SAVE_COMPATIBILITY_SCHEMA = "trainzlab-static-scenery-save-compatibility/1"
SAVE_COMPATIBILITY_DIRECTORY = "catalogues/static-scenery-save-compatibility"


def hash_bytes(raw):
    return sha256(raw).hexdigest()


def scene_references(value, hashes, prefix, count):
    if isinstance(value, dict):
        if "placementIndices" in value:
            shift_placement_indices(value, prefix, count)
        for key, child in value.items():
            value[key] = scene_references(child, hashes, prefix, count)
    elif isinstance(value, list):
        return [scene_references(child, hashes, prefix, count) for child in value]
    elif isinstance(value, str):
        return hashes.get(value, value)
    return value


def editor_mapping(path, editor_obs, original, added, prefix, count):
    document = read(path)
    seen = set()
    for row in document["records"]:
        actor = row["recordId"]
        source = original[actor]
        offset = row["recordOffset"]
        identity, tag, content, author = struct.unpack_from("<I4sII", editor_obs, offset - 4)
        signed = author if author < 1 << 31 else author - (1 << 32)
        if (actor in seen or identity != actor or tag.decode("ascii") != row["tag"] or row["tag"] != source["tag"] or
                packed_kuid(content, author) != source["sourceKuid"] or row["kuid"] not in (
                    source["sourceKuid"], source["sourceKuid"].rsplit(":", 1)[0], f"{signed}:{content}")):
            raise ValueError(f"Editor occurrence owner differs from the retained source actor {actor}")
        seen.add(actor)
        if actor in added:
            if row["placementIndices"]:
                raise ValueError(f"Editor already provides geometry for new scenery actor {actor}")
            row["placementIndices"] = added[actor]
        else:
            shift_placement_indices(row, prefix, count)
    if seen != original.keys():
        raise ValueError("Editor scene mapping does not cover the same original actor bank")
    indices = [index for row in document["records"] for index in row["placementIndices"]]
    if sorted(indices) != list(range(len(indices))):
        raise ValueError("Updated editor scene mapping is not a complete unique occurrence census")
    return compact_bytes(document)


def retain_static_save_compatibility(directory, edits, declaration, existing):
    """Keep the exact previous ledger for a verifiable visual-only refresh."""
    old_manifest = (directory / "manifest.json").read_bytes()
    old_source = (directory / SOURCE).read_bytes()
    old_digest = hash_bytes(old_source)
    new_digest = hash_bytes(edits[SOURCE])
    old_token, new_token = old_digest.encode("ascii"), new_digest.encode("ascii")
    old_pins = json.loads(old_manifest).get("externalMapNames98", {}).get("junctionSourceMembers", {})
    if old_pins.get(SOURCE) != old_digest or old_manifest.count(old_token) != 1:
        return
    preserved_manifest = old_manifest.replace(old_token, new_token)
    if preserved_manifest.count(new_token) != 1 or json.loads(preserved_manifest) != json.loads(edits["manifest.json"]):
        return
    for kind, entry in declaration["catalogues"].items():
        name = entry["file"]
        if kind != EXTERNAL_KIND and name in edits:
            previous = (directory / name).read_bytes()
            if json.loads(previous.replace(old_token, new_token)) != json.loads(edits[name]):
                return

    old_manifest_sha = hash_bytes(old_manifest)
    predecessors = []
    if previous := (existing or {}).get("saveResumeCompatibility"):
        if (previous["schema"], previous["currentManifestSha256"]) != (SAVE_COMPATIBILITY_SCHEMA, old_manifest_sha):
            raise ValueError("Existing scene save compatibility differs from the original manifest")
        for row in previous["predecessors"]:
            digest = row["sourceScenerySha256"]
            manifest_sha = row["manifestSha256"]
            predecessor = old_manifest.replace(old_token, digest.encode("ascii"))
            if hash_bytes(predecessor) != manifest_sha:
                raise ValueError("Existing scene save compatibility has an unauthenticated predecessor")
            pinned(member(directory, f"{SAVE_COMPATIBILITY_DIRECTORY}/{digest}.json"), digest)
            predecessors.append(row)

    predecessors.append(dict(manifestSha256=old_manifest_sha, sourceScenerySha256=old_digest))
    supplement = json.loads(edits[EXTERNAL_DECLARATION])
    supplement["saveResumeCompatibility"] = dict(schema=SAVE_COMPATIBILITY_SCHEMA,
        currentManifestSha256=hash_bytes(preserved_manifest), predecessors=predecessors)
    edits[f"{SAVE_COMPATIBILITY_DIRECTORY}/{old_digest}.json"] = old_source
    edits["manifest.json"] = preserved_manifest
    edits[EXTERNAL_DECLARATION] = compact_bytes(supplement)


def prepare(input_plan, output, configs, projections=(), stock_assets=None, external=None, *, allow_smoke=False):
    input_plan = input_plan.resolve(strict=True)
    plan = read(input_plan)
    source = (input_plan.parent / plan["assets"]).resolve(strict=True)
    if plan["schema"] != "trainzlab-classic-playtest-input/1" or output.exists() or output.resolve().is_relative_to(source):
        raise ValueError("Expected a Classic playtest input and a fresh, separate output directory")
    map_id = plan["map"]
    route = Path("maps") / map_id
    directory = member(source, (route / "manifest.json").as_posix()).parent
    declaration_name = "route-catalogues.json"
    pinned(directory / "manifest.json", plan["mapSha256"])
    pinned(directory / declaration_name, plan["cataloguesSha256"])
    declaration = read(directory / declaration_name)
    original_obs = directory / "native-source/route/mapfile.obs"
    actors = list(actor_rows(original_obs.read_bytes()))
    input_scenery = {row["recordId"]: row for row in read(directory / SOURCE)["records"]}
    if allow_smoke and not external:
        raise ValueError("Prepared route smoke needs an external scenery bank")
    if external:
        existing = None
        if existing_item := declaration["catalogues"].get(EXTERNAL_KIND):
            if existing_item["file"] != EXTERNAL_DECLARATION:
                raise ValueError("Existing Classic scenery supplement has an unexpected declaration path")
            path = member(directory, EXTERNAL_DECLARATION)
            pinned(path, existing_item["sha256"])
            existing = read(path)
        counts = set()
        for name, expected in plan.get("editorDescriptors", {}).items():
            path = member(source, name)
            pinned(path, expected)
            descriptor = read(path)
            mapping = descriptor["mapping"]
            pin, = (row["sha256"] for row in descriptor["files"] if row["path"] == mapping)
            path = member(source, mapping)
            pinned(path, pin)
            rows = read(path)["records"]
            occurrences = sorted(index for row in rows for index in row["placementIndices"])
            if occurrences != list(range(len(occurrences))):
                raise ValueError("The editor scene does not own every previous occurrence exactly once")
            if existing is not None:
                first = existing["first"]
                runtime_tail = sorted((index, row["recordId"]) for row in input_scenery.values()
                                      for index in row["placementIndices"] if index >= first)
                editor_tail = [(index, row["recordId"]) for row in rows
                               for index in row["placementIndices"] if index >= first]
                if sorted(editor_tail) != runtime_tail:
                    raise ValueError("The existing scenery supplement has different editor and runtime owners")
            counts.add(len(occurrences))
        prefix, = counts
        edits, prefix, count = prepare_external_scene(map_id, plan["kuid"], directory, actors,
                                                       external, prefix, compact_bytes, existing=existing,
                                                       allow_smoke=allow_smoke)
    elif projections:
        edits, prefix, count = append_passive_trackside(directory, map_id, stock_assets or source, actors,
                                                       [read(path) for path in projections], configs, resolve_configs)
    else:
        prefix = len(read_tlsp((directory / PLACEMENTS).read_bytes())[0])
        edits, coverage = prepare_static_scene(source, directory, actors, configs, resolve_configs)
        count = coverage.get("addedParts", 0)
    if not edits:
        raise ValueError(f"No additional installed scenery was admitted for {map_id}")
    new_scenery = json.loads(edits[SOURCE])["records"]
    added = {row["recordId"]: row["placementIndices"] for row in new_scenery
             if row["placementIndices"] and not input_scenery[row["recordId"]]["placementIndices"]}
    if sorted(index for values in added.values() for index in values) != list(range(prefix, prefix + count)):
        raise ValueError("Prepared scenery did not fill the expected placement insertion")

    hashes = {hash_bytes((directory / name).read_bytes()): hash_bytes(edits[name])
              for name in (SOURCE, ASSEMBLY, ATTACHMENTS) if name in edits}
    edits["manifest.json"] = compact_bytes(scene_references(read(directory / "manifest.json"), hashes, prefix, count))
    for item in declaration["catalogues"].values():
        name = item["file"]
        path = member(directory, name)
        pinned(path, item["sha256"])
        before = read(path)
        after = scene_references(json.loads(edits[name]) if name in edits else read(path), hashes, prefix, count)
        if name in edits or after != before:
            edits[name] = compact_bytes(after)
            item["sha256"] = hash_bytes(edits[name])
    if external:
        retain_static_save_compatibility(directory, edits, declaration, existing)
        declaration["catalogues"][EXTERNAL_KIND] = dict(file=EXTERNAL_DECLARATION,
                                                        sha256=hash_bytes(edits[EXTERNAL_DECLARATION]))
    pins = declaration.get("playtestSources", {})
    for name in tuple(pins):
        path = Path(name)
        if path.is_relative_to(route) and (relative := path.relative_to(route).as_posix()) in edits:
            pins[name] = hash_bytes(edits[relative])
    edits[declaration_name] = compact_bytes(declaration)
    map_sha = hash_bytes(edits["manifest.json"])
    catalogue_sha = hash_bytes(edits[declaration_name])
    marker_name = "classic-free-drive.json"
    if plan.get("localFreeDrive") is True and (directory / marker_name).is_file():
        marker = read(member(directory, marker_name))
        expected = dict(schema="trainzlab-classic-free-drive/1", map=map_id, routeKuid=plan["kuid"],
                        manifestSha256=plan["mapSha256"], cataloguesSha256=plan["cataloguesSha256"])
        if marker != expected:
            raise ValueError("Existing Free Drive marker differs from the input scene plan")
        edits[marker_name] = compact_bytes(dict(expected, manifestSha256=map_sha, cataloguesSha256=catalogue_sha))
    plan["mapSha256"] = map_sha
    plan["cataloguesSha256"] = catalogue_sha

    drifted_editor_pins = {}
    for name, expected in plan.get("editorDescriptors", {}).items():
        path = member(source, name)
        pinned(path, expected)
        descriptor = read(path)
        mapping_name = Path(descriptor["mapping"]).relative_to(route).as_posix()
        if mapping_name not in edits:
            obs_path = member(source, descriptor["sceneObs"])
            obs_pin, = (row["sha256"] for row in descriptor["files"] if row["path"] == descriptor["sceneObs"])
            pinned(obs_path, obs_pin)
            edits[mapping_name] = editor_mapping(member(source, descriptor["mapping"]), obs_path.read_bytes(),
                                                input_scenery, added, prefix, count)
        for item in descriptor["files"]:
            path = Path(item["path"])
            if path.is_relative_to(route) and (relative := path.relative_to(route).as_posix()) in edits:
                if (actual := hash_bytes((source / path).read_bytes())) != item["sha256"]:
                    drifted_editor_pins.setdefault(name, {})[item["path"]] = {"declared": item["sha256"], "actual": actual}
                item["sha256"] = hash_bytes(edits[relative])
        relative = Path(name).relative_to(route).as_posix()
        edits[relative] = compact_bytes(descriptor)
        plan["editorDescriptors"][name] = hash_bytes(edits[relative])

    root = output / "TrainzResources"
    for relative, original in iter_members(directory):
        target = root / route / relative
        target.parent.mkdir(parents=True, exist_ok=True)
        if relative.as_posix() not in edits:
            link_route_member(original, target)
    for name, raw in edits.items():
        target = root / route / name
        target.parent.mkdir(parents=True, exist_ok=True)
        with target.open("xb") as stream:
            stream.write(raw)
    shared = {name: pin for name, pin in (declaration.get("playtestSources", {}) | plan["sidecars"]).items()
              if not Path(name).is_relative_to(route)}
    shared["manifest.json"] = hash_bytes((source / "manifest.json").read_bytes())
    for name, expected in shared.items():
        original = member(source, name)
        pinned(original, expected)
        target = root / name
        target.parent.mkdir(parents=True, exist_ok=True)
        link_route_member(original, target)
    plan["assets"] = root.name
    if "kuidPackages" in plan:
        plan["kuidPackages"] = {os.fspath((input_plan.parent / name).resolve()): pin for name, pin in plan["kuidPackages"].items()}
    (output / "playtest-input.json").write_bytes(compact_bytes(plan))
    receipt = dict(map=map_id, sourcePlan=str(input_plan), sourceObsSha256=hash_bytes(original_obs.read_bytes()),
                   addedActors=added, meshParts=count, editedMembers={name: hash_bytes(raw) for name, raw in edits.items()},
                   preexistingEditorPinDrift=drifted_editor_pins)
    prefix_name = "externalSceneryPrefix" if external else "installedTracksidePrefix" if projections else "tlspPrefix"
    receipt[prefix_name] = prefix
    (output / "receipt.json").write_bytes(compact_bytes(receipt))
    return receipt


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("input", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--configs", nargs="+", type=Path, default=DEFAULT_CONFIGS)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--attachment-projection", action="append", type=Path, default=[])
    mode.add_argument("--external-scenery", type=Path, help="Prepared external stationary scenery bank to append")
    parser.add_argument("--allow-smoke", action="store_true",
                        help="Admit checked smoke descriptors when the target build has the route smoke receiver")
    parser.add_argument("--stock-assets", type=Path, help="Stock provider for passive mounted mesh catalogue entries")
    args = parser.parse_args()
    result = prepare(args.input, args.output, args.configs, args.attachment_projection, args.stock_assets, args.external_scenery,
                     allow_smoke=args.allow_smoke)
    print(f"{result['map']}: {len(result['addedActors'])} exact scenery owners and {result['meshParts']} added parts")
