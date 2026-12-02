"""Prepare a route-local model bank for exact saved Classic fixed-track actors."""

from collections import Counter
from contextlib import ExitStack
from decimal import Decimal
from hashlib import sha256
import json
import math
from pathlib import Path
import re
import struct
from tempfile import TemporaryDirectory

from build57_attachments import read_tlsp
from classic_compound_scene98 import encoded, route_bank
from import_local_kuid98 import MIB, Conversion, config_key, label, rights_restricted, scalar, scan_inputs, scenery_meshes
from normalize_local_route_obs98 import packed_kuid
from normalize_local_route_track98 import validate_trk


KIND = "classicFixedTrackShapes"
SCHEMA = "trainzlab-classic-fixed-track-shapes/1"
RELATIVE = "catalogues/classic-fixed-track-shapes.json"
BANK = "catalogues/classic-fixed-track-shapes"


def digest(data):
    return sha256(data).hexdigest()


def shape_source(source, scratch):
    cfg = source.config
    if (source.kind != "fixedtrack" or rights_restricted(cfg) or
            any(name in cfg for name in ("script", "class", "dighole", "nightmode", "soundscript", "season-selector")) or
            scalar(cfg, "light", 1) != 1):
        raise ValueError(f"Unsupported saved rigid fixed-track model: {label(source.key)}")
    build = Decimal(str(scalar(cfg, "trainz-build", 0)))
    if not build.is_finite() or not 0 < build <= Decimal("3.8"):
        raise ValueError(f"Fixed-track provider exceeds Trainz 12: {label(source.key)}")
    table = cfg.get("mesh-table")
    if not isinstance(table, dict) or not all(isinstance(part, dict) and part.keys() <= {"mesh", "auto-create"}
                                               for part in table.values()):
        raise ValueError(f"Fixed-track model requires rigid auto-created mesh slots: {label(source.key)}")
    definitions = cfg.get("attached-track")
    if not isinstance(definitions, dict) or not definitions:
        raise ValueError(f"Expected authored attached-track slots for {label(source.key)}")
    tracks = []
    for slot in definitions.values():
        if (not isinstance(slot, dict) or slot.keys() - {"track", "useadjoiningtracktype", "vertices"} or
                scalar(slot, "useadjoiningtracktype") != 0 or not isinstance(vertices := slot.get("vertices"), dict) or
                list(vertices) != ["0", "1"] or any(not isinstance(point, str) or not point for point in vertices.values()) or
                (track := config_key(slot.get("track"))) is None):
            raise ValueError(f"Fixed-track slot requires its two named vertices and exact authored track: {label(source.key)}")
        tracks.append(dict(kuid=label(track), vertices=list(vertices.values())))
    directory = scratch / "source"
    source.extract(directory)
    conversion = Conversion(directory)
    pins, anchors = {}, []
    for reference in scenery_meshes(cfg):
        mesh = conversion.files[conversion.resolve_mesh(reference)]
        pins[reference] = digest(mesh.read_bytes())
        conversion.add_mesh(reference, source.name, typed_finishes=True, typed_scenery_lighting=True, smoke_anchors=anchors)
    named = Counter(anchor["name"] for anchor in anchors)
    if not conversion.meshes or any(named[point] != 1 for slot in tracks for point in slot["vertices"]):
        raise ValueError(f"Fixed-track attachment point is missing or ambiguous: {label(source.key)}")
    mesh_path = scratch / "meshes.bin"
    conversion.mesh_file(mesh_path)
    files = dict({"meshes.bin": mesh_path.read_bytes(), "materials.json": encoded(conversion.materials)},
                 **{"textures/" + name: data for name, data in conversion.images.items()})
    return dict(name=source.name, configSha256=digest(source.config_bytes), sourceMeshes=pins,
                parts=len(conversion.meshes), attachedTrack=tracks,
                files={name: digest(data) for name, data in files.items()}), files


def prepare_fixed_track_shapes(directory, map_id, route_kuid, obs, track, sources, effective):
    previous_path = directory / "route-catalogues.json"
    previous = (json.loads(previous_path.read_bytes()).get("catalogues", {}).get(KIND)
                if previous_path.is_file() else None)
    if not sources and previous is None:
        return {}, None
    obs_pin, track_pin = digest(obs), digest(track)
    special = [row for row in json.loads(effective("special_records.json"))
               if row.get("classification") == "fixedtrack" and route_bank(row)]
    scenery = json.loads(effective("source_scenery.json"))
    ledger = {row["recordId"]: row for row in scenery["records"] if row["tag"] == "TXFm" and route_bank(row)}
    existing, models = {}, {}
    if previous is not None:
        raw = effective(RELATIVE)
        existing = json.loads(raw)
        if (previous["file"] != RELATIVE or previous["sha256"] != digest(raw) or
                (existing["schema"], existing["map"], existing["routeKuid"], existing["obsSha256"], existing["trackSha256"])
                != (SCHEMA, map_id, route_kuid, obs_pin, track_pin)):
            raise ValueError("Retained fixed-track shape bank has different route inputs")
        models = existing["models"]
        for index, (wire, model) in enumerate(models.items()):
            if model["slot"] != index:
                raise ValueError("Retained fixed-track model has a different catalogue slot")
            for name, pin in model["files"].items():
                if (not isinstance(pin, str) or not re.fullmatch(r"[0-9a-f]{64}", pin) or
                        name not in ("meshes.bin", "materials.json", "textures/" + pin + ".png") or
                        digest(effective(f"{BANK}/{index}/{name}")) != pin):
                    raise ValueError(f"Retained fixed-track shape differs: {wire}/{name}")
    owned = set(existing.get("actors", []))
    targets = [row for row in special if row["recordId"] in owned or not ledger[row["recordId"]]["placementIndices"]]
    if not targets:
        return {}, None
    wanted = {tuple(map(int, row["sourceKuid"].split(":"))) for row in targets}
    added = {}
    with ExitStack() as scope:
        selected, errors = {}, []
        for source in scan_inputs(sources, scope, errors, archive_limit=256 * MIB):
            if source.key not in wanted:
                continue
            if source.key in selected:
                raise ValueError(f"Ambiguous exact fixed-track model: {label(source.key)}")
            selected[source.key] = source
        if errors:
            raise ValueError(f"Unable to read a supplied fixed-track model: {errors[0]}")
        for key, source in sorted(selected.items()):
            wire = label(key)
            slot = models[wire]["slot"] if wire in models else len(models)
            with TemporaryDirectory(dir=directory, prefix=".fixed-track-model-") as temp:
                model, files = shape_source(source, Path(temp))
            model["slot"] = slot
            if wire in models and model != models[wire]:
                raise ValueError(f"Supplied fixed-track model differs from the retained revision: {wire}")
            models[wire] = model
            added.update({f"{BANK}/{slot}/{name}": data for name, data in files.items()})
    targets = [row for row in targets if row["sourceKuid"] in models]
    if not targets or {row["sourceKuid"] for row in targets} != models.keys():
        raise ValueError("Supplied fixed-track models have no matching uncovered saved owner")

    _, frames = validate_trk(track)
    rails = {handle: packed_kuid(*struct.unpack_from("<II", track, offset + 4))
             for tag, offset, handle in frames if tag == "tSkt"}
    assigned = {row["recordId"] for row in targets}
    placed, _ = read_tlsp(effective("scenery.bin"))
    others = [index for row in scenery["records"]
              if (row["tag"] != "TXFm" or not route_bank(row) or row["recordId"] not in assigned)
              for index in row["placementIndices"]]
    first = part = max(len(placed), max(others, default=-1) + 1)
    for row in targets:
        record = ledger[row["recordId"]]
        model = models[row["sourceKuid"]]
        words = record["sourcePoseWords"]
        expected = sorted(tuple(map(int, slot["kuid"].split(":"))) for slot in model["attachedTrack"])
        actual = sorted(tuple(map(int, rails[outlet["handle"]].split(":"))) for outlet in row["outlets"])
        # The original saved map can already carry a newer revision of the
        # declared same-family rail. Keep its exact TRK record and resource.
        same_tracks = len(actual) == len(expected) and all(
            saved[:2] == declared[:2] and saved[2] >= declared[2]
            for saved, declared in zip(actual, expected))
        yaw, pitch, elevation = struct.unpack("<3f", struct.pack("<3I", *words[4:7]))
        if (record["sourceKuid"] != row["sourceKuid"] or row["chump"].get("__declared_len", 0) or
                not math.isfinite(yaw) or pitch != 0 or elevation != 0 or not same_tracks):
            raise ValueError(f"Fixed-track saved actor differs from the supplied rigid model: {row['recordId']}")
        record["placementIndices"] = list(range(part, part + model["parts"]))
        record["runtimeSupported"] = True
        part += model["parts"]
    added["source_scenery.json"] = encoded(scenery)
    proof = dict(schema=SCHEMA, map=map_id, routeKuid=route_kuid, obsSha256=obs_pin, trackSha256=track_pin,
                 sceneSha256=digest(added["source_scenery.json"]), sourceSpecialSha256=digest(effective("special_records.json")),
                 first=first, parts=part-first, actors=[row["recordId"] for row in targets], models=models)
    return added, proof
