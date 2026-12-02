"""Compare prepared Classic fixed-track owners with the original Drehscheibe banks."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
import struct
from tempfile import TemporaryDirectory

from build_route_catalogues98 import actor_rows, prepare_fixed_track_shapes
from classic_compound_scene98 import compound_source, encoded, graph_source, prepare_compound_scene
from classic_fixed_track_shapes98 import KIND, RELATIVE
from classic_map_names98 import build_map_names
from classic_scene_seed98 import seed_classic_scene
from import_local_kuid98 import Conversion, config_key, scalar, scan_cdp, scenery_meshes
from source_semantics62 import _array, _base


def shape_readback(archive, output, actors):
    """Prepare the real rigid model for the isolated shape acquisition probe."""
    errors = []
    key, = {tuple(map(int, actor["sourceKuid"].split(":"))) for actor in actors}
    sources = [source for source in scan_cdp(archive, errors) if source.key == key]
    if errors or len(sources) != 1 or sources[0].kind != "fixedtrack":
        raise ValueError("No exact fixed-track model provider in the supplied archive")
    source = sources[0]
    definitions = source.config["attached-track"]
    configs = [dict(kuid=config_key(row["track"]), adjoining=scalar(row, "useadjoiningtracktype"),
                    endpoints=list(row["vertices"].values())) for row in definitions.values()]
    if any(row["adjoining"] != 0 for row in configs) or any(len(actor["outlets"]) != len(configs) for actor in actors):
        raise ValueError("The fixture needs the authored fixed stretches and exact endpoint count")
    with TemporaryDirectory(dir=output) as tmp:
        directory = Path(tmp) / "source"
        source.extract(directory)
        geometry = Conversion(directory)
        pins, anchors = {}, []
        for ref in scenery_meshes(source.config):
            mesh = geometry.files[geometry.resolve_mesh(ref)]
            pins[ref] = sha256(mesh.read_bytes()).hexdigest()
            geometry.add_mesh(ref, source.name, typed_finishes=True, typed_scenery_lighting=True, smoke_anchors=anchors)
        actual = {anchor["name"] for anchor in anchors}
        expected = {point for row in configs for point in row["endpoints"]}
        if not geometry.meshes or not expected <= actual:
            raise ValueError("The original fixed-track mesh lacks its exact authored attachment points")
        model = output / "shape"
        (model / "textures").mkdir(parents=True)
        geometry.mesh_file(model / "meshes.bin")
        (model / "materials.json").write_bytes(encoded(geometry.materials))
        for name, raw in geometry.images.items():
            (model / "textures" / name).write_bytes(raw)
        (model / "receipt.json").write_bytes(encoded(dict(archive=str(archive),
            archiveSha256=sha256(archive.read_bytes()).hexdigest(), configSha256=sha256(source.config_bytes).hexdigest(),
            kuid=actors[0]["sourceKuid"], name=source.name, modelInputs=pins, parts=len(geometry.meshes),
            attachmentNames=sorted(actual), trackDeclarations=configs,
            files={path.relative_to(model).as_posix(): sha256(path.read_bytes()).hexdigest()
                   for path in model.rglob("*") if path.is_file()})))


def check_model_bank(archive, output, directory, route_kuid, obs, track, prepared):
    map_id = "fixedtrack-check"
    production = output / "production"
    production.mkdir()
    changes, proof = prepare_fixed_track_shapes(directory, map_id, route_kuid, obs, track,
                                                [archive], prepared.__getitem__)
    if not proof or proof["parts"] <= 0:
        raise ValueError("The production route builder did not prepare the fixed-track shapes")
    declaration = dict(schema="trainzlab-route-catalogues/1", map=map_id, pending={},
                       catalogues={KIND: dict(file=RELATIVE, sha256=sha256(encoded(proof)).hexdigest())})
    for name, data in (changes | {RELATIVE: encoded(proof), "route-catalogues.json": encoded(declaration),
                                  "special_records.json": prepared["special_records.json"]}).items():
        path = production / name
        path.parent.mkdir(exist_ok=True, parents=True)
        path.write_bytes(data)

    def effective(name):
        path = production / name
        return path.read_bytes() if path.is_file() else prepared[name]

    retained, reread = prepare_fixed_track_shapes(production, map_id, route_kuid, obs, track, [], effective)
    if reread != proof or retained != {"source_scenery.json": changes["source_scenery.json"]}:
        raise ValueError("Rebuilding without the source archive changed the fixed-track provider binding")
    print(f"The opt-in route bank prepared {proof['parts']} original placements and reproduced every index on rebuild.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("oracle", type=Path)
    parser.add_argument("out", type=Path)
    parser.add_argument("--model-source", type=Path)
    args = parser.parse_args()
    prior = json.loads(args.oracle.read_bytes())
    archive = Path(prior["archive"])
    route_kuid = ":".join(map(str, prior["route"]))
    args.out.mkdir(parents=True)
    with TemporaryDirectory(dir=args.out) as tmp:
        directory = Path(tmp) / "route"
        errors = []
        owners = [asset for asset in scan_cdp(archive, errors) if tuple(prior["route"]) == asset.key]
        if errors or len(owners) != 1 or sha256(archive.read_bytes()).hexdigest() != prior["archiveSha256"]:
            raise ValueError("Original Classic source archive differs from its receipt")
        owners[0].extract(directory)
        obs = (directory / "mapfile.obs").read_bytes()
        trk = (directory / "mapfile.trk").read_bytes()
        if [sha256(raw).hexdigest() for raw in (obs, trk)] != [prior["obsSha256"], prior["trkSha256"]]:
            raise ValueError("Original Classic OBS or TRK differs from its receipt")
        links, _ = graph_source(trk)
        source, population = compound_source(obs, links)
        fixed = [row for row in source if row["tag"] == "TXFm"]
        expected = [(r["id"], r["offset"], r["kuid"], r["outlets"], r["knotUse"]) for r in prior["rows"]]
        actual = [(r["recordId"], r["offset"], r["sourceKuid"], r["outlets"], r["knotStates"]) for r in fixed]
        if json.dumps(actual) != json.dumps(expected):
            raise ValueError("Prepared fixed-track actor, endpoints or knots differ from the independent readback")
        names = build_map_names(obs, trk, route_kuid)
        if [r[0] for r in names["actors"] if r[1] == "TXFm"] != [r["recordId"] for r in fixed]:
            raise ValueError("Original fixed-track names did not reach the route MapNames ledger")

        # Keep the check independent of unrelated junction and terrain preparation.
        (directory / "trackside_scripts.json").write_bytes(b"{}")
        ledgers, _ = seed_classic_scene(directory, list(actor_rows(obs)))
        seed = {key: value if isinstance(value, bytes) else encoded(value) for key, value in ledgers.items()}
        changes, report = prepare_compound_scene(directory, directory, route_kuid, obs, trk, seed)
        special = [r for r in json.loads(changes["special_records.json"]) if r["tag"] == "TXFm"]
        if json.dumps(special) != json.dumps(fixed) or report["fixedTracks"] != prior["actors"]:
            raise ValueError("Prepared scene did not retain every fixed-track owner")
        handles = sum(len(r["outlets"]) for r in special)
        if handles != prior["attachedTrackHandles"]:
            raise ValueError("Prepared fixed tracks omitted original track handles")
        reread, _ = prepare_compound_scene(directory, directory, route_kuid, obs, trk, seed | changes)
        if "special_records.json" in reread:
            raise ValueError("Repeated preparation changed the fixed-track owner rows")

        first = fixed[0]
        start = first["offset"] + 16
        size, = struct.unpack_from("<I", obs, start - 4)
        body = obs[start:start + size]
        _, subclass = _base(body)
        _, spans = _array(body, subclass + 4)
        _, knots = _array(body, spans)
        refused = {}
        for label, offset, value in (("version", subclass, 1), ("handle", spans + 4, 0xFFFFFFFF),
                                     ("knotUse", knots + 8, 0)):
            corrupted = bytearray(obs)
            struct.pack_into("<I", corrupted, start + offset, value)
            try:
                compound_source(corrupted, links)
            except ValueError as error:
                refused[label] = str(error)
            else:
                raise ValueError(f"Corrupt fixed-track {label} was admitted")
        for name, data in (("mapfile.obs", obs), ("mapfile.trk", trk),
                           ("source_scenery.json", seed["source_scenery.json"]),
                           ("special_records.json", changes["special_records.json"]),
                           ("host-report.json", encoded(dict(report, attachedTrackHandles=handles,
                                                            negativeCases=refused)))):
            (args.out / name).write_bytes(data)
        if args.model_source:
            shape_readback(args.model_source, args.out, fixed)
            check_model_bank(args.model_source, args.out, directory, route_kuid, obs, trk, seed | changes)
        print(f"Matched {len(fixed)} fixed-track actors and {handles} ordered TRK handles in the {population}-actor OBS.")
        print("Repeated scene preparation preserved the rows. Corrupt version, handle and knot-use words refused.")


if __name__ == "__main__":
    main()
