"""Prepare Northbay's saved route banks and editor-only scenery index."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
import struct

from normalize_local_route_obs98 import packed_kuid
from read_legacy_route_obs98 import HEADER, TRAILER, read_legacy_obs


MAP = "northbay-county-ts10"
KUID = "44700:829045:1"
FRAME = struct.Struct("<I4sIII")
ORIGINAL_OBS = "4d5aa9dd2606abc394391ba6cb852644ec02beceab4ea76349037fa00b38f7eb"
EDITOR_OBS = "79ee52f83d25a04f9a8dcb196e0b3931f9e9c01d03415d8eba95f0f05d5c7df5"
PLACEMENTS = "754c3db3b134aaf439f31937ba76f3ab0a440805e4b64b541069aa311c04ccbc"
PHYSICAL = "42563117d3ec9416681c349f36a2ba51af8e09049ea929cf0b28a2be1db3a315"
ROUTE_FILES = {
    "config.chump": "305de46e36df795a84a8fb26c6750b610bca0a1e618a731cf8438a5428387972",
    "mapfile.bmk": "1daebdf76e92b1e78e490f3c29be150de64d52285dcc3702c006225650b6640d",
    "mapfile.gnd": "557dcfd4e957fd5f9bffeb43f5762f5dda9457df9fbce670ba1826d4bfc0029a",
    "mapfile.trk": "627a1e2a12f018e6dd2662f384cfb4731426e56cdec805ba357f1e9f3e55b7c5",
    "mapfile.trc": "cd48c7eb4101a76df0ecb5719adc9de5f35485ac04dcca3185b09c8c1f274028",
    "mapfile.lyr": "a4d45c81d95d12be53fec0ec597759af9fd114a626cfd8f369a58e74210bd493",
}


def checked(path, digest):
    content = path.read_bytes()
    if sha256(content).hexdigest() != digest:
        raise ValueError(f"Unexpected Northbay input: {path}")
    return content


def scenery_map(source_obs, editor_obs, rendered, physical_rows, models):
    if not editor_obs.startswith(HEADER) or rendered["schema"] != "source-scenery/1" or rendered["sourceObsSha256"] != ORIGINAL_OBS:
        raise ValueError("The Northbay scenery index belongs to another object bank")
    saved = {row["recordId"]: row for row in rendered["records"]}
    if len(saved) != len(rendered["records"]):
        raise ValueError("Duplicate scene actor identity")
    old_at = new_at = len(HEADER)
    records = []
    occurrences = set()
    physical = {}
    next_occurrence = 27_014
    for row in physical_rows:
        actor = row["actor"]
        count = len(models[row["selected"]]["parts"])
        if actor in physical or count == 0:
            raise ValueError(f"Duplicate or empty physical trackside model: {actor}")
        physical[actor] = row, list(range(next_occurrence, next_occurrence + count))
        next_occurrence += count
    alias_count = 0
    for actor in read_legacy_obs(source_obs):
        row = saved.pop(actor.id)
        native_key = packed_kuid(actor.content, actor.packed_user)
        tag = actor.tag.decode("ascii")
        if (row["recordOffset"], row["sourceKuid"], row["tag"], row["sourcePoseWords"]) != (
                old_at + 4, native_key, tag, list(struct.unpack("<7I", actor.actor_wire[1:]))):
            raise ValueError(f"Saved native identity or pose disagrees with live mapping for {actor.id}")
        identity, cls, content, author, extent = FRAME.unpack_from(editor_obs, new_at)
        expected_extent = len(actor.body) + (1 if actor.tag == b"sbom" else 2)
        if (identity, cls, content, author, extent) != (actor.id, actor.tag, actor.content, actor.packed_user, expected_extent):
            raise ValueError(f"Editor framing disagrees for {actor.id}")
        indices = row["placementIndices"]
        if actor.id in physical:
            source, parts = physical.pop(actor.id)
            if indices or source["wire"] != native_key or source["rawTagOffset"] != old_at + 4 or source["tag"] != tag:
                raise ValueError(f"Physical trackside owner differs from the saved source for {actor.id}")
            handle, distance, forward = actor.track_coordinate
            distance_word, = struct.unpack("<I", struct.pack("<f", distance))
            if (source["handle"], source["distanceBits"], source["forward"]) != (handle, distance_word, forward):
                raise ValueError(f"Physical trackside owner has a different saved track coordinate for {actor.id}")
            indices = parts
        for index in indices:
            if not isinstance(index, int) or index < 0 or index in occurrences:
                raise ValueError(f"Invalid or shared placement index for {actor.id}: {index}")
            occurrences.add(index)
        signed_author = struct.unpack("<i", struct.pack("<I", author))[0]
        wire = f"{signed_author}:{content}"
        alias_count += wire != row["kuid"]
        records.append(dict(recordId=identity, recordOffset=new_at + 4, tag=tag,
                            kuid=wire, placementIndices=indices))
        old_at += FRAME.size + len(actor.body)
        new_at += FRAME.size + extent
    if saved or physical or source_obs[old_at:] != TRAILER or editor_obs[new_at:] != TRAILER:
        raise ValueError("The full source and editor banks do not end at the same object")
    if len(records) != 22_326 or occurrences != set(range(next_occurrence)):
        raise ValueError("Unexpected scene actor or occurrence inventory")
    return dict(schema="source-scenery/1", sourceObsSha256=EDITOR_OBS, records=records,
                extractionSkipped=rendered["extractionSkipped"]), alias_count, next_occurrence


def generate(stage, objects, legacy, output):
    map_root = stage / "maps" / MAP
    manifest = json.loads((map_root / "manifest.json").read_bytes())
    if manifest["id"] != MAP or manifest["sourceRoute"] != {"kuid": KUID, "config": "native-source/route"}:
        raise ValueError("Northbay editor inputs must come from the exact TS10 route")
    source = map_root / "native-source/route"
    raw = checked(source / "mapfile.obs", ORIGINAL_OBS)
    prepared = checked(objects, EDITOR_OBS)
    if manifest["externalNorthbayPhysicalTrackside98"]["receiptSha256"] != PHYSICAL:
        raise ValueError("The physical trackside bank differs from the current Northbay fixture")
    physical_dir = map_root / "external-northbay-physical-trackside"
    physical = json.loads(checked(physical_dir / "receipt.json", PHYSICAL))
    actor_rows = json.loads(checked(physical_dir / "placements.json", physical["members"]["placements.json"]))
    if len(actor_rows) != 51 or physical["obsSha256"] != ORIGINAL_OBS or physical["trackSha256"] != ROUTE_FILES["mapfile.trk"]:
        raise ValueError("The physical trackside bank differs from the saved OBS and TRK")
    mapping, aliases, parts = scenery_map(raw, prepared, json.loads(checked(map_root / "source_scenery.json", PLACEMENTS)),
                                        actor_rows, physical["models"])
    sources = {name: source / name for name in ("config.chump", "mapfile.bmk", "mapfile.gnd")}
    sources["mapfile.trk"] = map_root / "authored_route.trk"
    for name in ("mapfile.trc", "mapfile.lyr"):
        sources[name] = legacy / "derived/route" / name
    retained = {name: checked(path, ROUTE_FILES[name]) for name, path in sources.items()}

    output.mkdir()
    route = output / "route"
    route.mkdir()
    for name, content in retained.items():
        (route / name).write_bytes(content)
    (route / "mapfile.obs").write_bytes(prepared)
    encoded = json.dumps(mapping, ensure_ascii=False, separators=(",", ":")).encode("utf-8") + b"\n"
    (output / "source_scenery.json").write_bytes(encoded)
    receipt = dict(schema="trainzlab-northbay-editor-scene/1", mapId=MAP, routeKuid=KUID,
                   originalObsSha256=ORIGINAL_OBS, originalPlacementMapSha256=PLACEMENTS,
                   actors=len(mapping["records"]), liveMeshOccurrences=parts, physicalTracksideActors=len(actor_rows),
                   bridgedWireKeys=aliases,
                   members={"route/" + name: value for name, value in ROUTE_FILES.items()})
    receipt["members"].update({"route/mapfile.obs": EDITOR_OBS, "source_scenery.json": sha256(encoded).hexdigest()})
    (output / "receipt.json").write_text(json.dumps(receipt, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("stage", "objects", "legacy", "output"):
        parser.add_argument(name, type=Path)
    args = parser.parse_args()
    generate(args.stage, args.objects, args.legacy, args.output)
