"""Prepare exact Highland GND14 and its installed renderer paint bank."""

import argparse
from pathlib import Path
import struct
from tempfile import TemporaryDirectory
from types import SimpleNamespace

from normalize_local_route_obs98 import packed_kuid
from prepare_external_route_ground98 import prepare as prepare_ground
from prepare_legacy_route_import98 import SCHEMA, pin
from stage_highland_scene_preparation98 import digest, link, read, write


MAP = "highland-valley-industries-legacy"
KUID = "946830:100004:0"
GROUND_SHA = "a8d5ab843e0ed5c62f9781334625b93b7be18fcad3cf6c260a78db72ddd7db71"
TRACK_SHA = "2c81a7fbb73d006ba26aef959aff3d31da3e5a78cea70c364b88e44270db8ca8"
NATIVE_INPUTS = ("terrain.bin", "authored_terrain.bin", "authored_terrain.json", "authored_route.trk",
                 "authored_route.json")


def verify_paint(source, target):
    ground = read(target / "manifest.json")
    entries = ground["entries"]
    keys = [row["wireKuid"] for row in entries]
    if len(set(keys)) != 51 or any(row["wireKuid"] != row["bindingKuid"] for row in entries):
        raise ValueError("Expected all 51 exact authored Highland paint keys")
    primary = (target / "ground.bin").read_bytes()
    layers = (target / "ground_layers.bin").read_bytes()
    if (primary[:10] != b"TLGT" + struct.pack("<IH", 1, len(keys)) or
            layers[:12] != b"TLGL" + struct.pack("<II", 1, ground["vertexCount"])):
        raise ValueError("Runtime ground or layer header changed")
    at = 10
    for row in entries:
        size, = struct.unpack_from("<I", primary, at)
        at += 4
        if primary[at:at + size].decode("utf-8") != row["diffuse"]["texture"]:
            raise ValueError("Runtime ground texture palette order changed")
        at += size
    strongest = list(struct.iter_unpack("<H", primary[at:]))
    if len(strongest) != ground["vertexCount"]:
        raise ValueError("Runtime dominant paint buffer extent changed")
    source_at, layer_at, placements = 0, 12, 0
    for selected, in strongest:
        count = source[source_at]
        if count != layers[layer_at] or not 1 <= count <= 3:
            raise ValueError("Paint layer multiplicity differs from the source")
        source_at += 1
        layer_at += 1
        weights = {}
        for _ in range(count):
            content, packed, weight, rotation = struct.unpack_from("<IIBB", source, source_at)
            index, runtime_weight, runtime_rotation = struct.unpack_from("<HBB", layers, layer_at)
            if (keys[index], runtime_weight, runtime_rotation) != (packed_kuid(content, packed), weight, rotation):
                raise ValueError("Paint KUID, blend weight or rotation differs from the GND14 source")
            weights[index] = max(weight, weights.get(index, 0))
            source_at += 10
            layer_at += 4
        if weights.get(selected) != max(weights.values()):
            raise ValueError("Runtime dominant paint does not match an authored greatest weight")
        placements += count
    if source_at != len(source) or layer_at != len(layers):
        raise ValueError("Unconsumed source or runtime paint bytes")
    return placements


def prepare(queued, assets, output):
    if output.exists():
        raise FileExistsError("Choose a new scene component destination")
    receipt = read(queued / "receipt.json")
    if (receipt["schema"] != SCHEMA or receipt["status"] != "prepared" or receipt["mapKuid"] != KUID or
            receipt["formats"]["groundBoards"] != 18 or receipt["members"]["mapfile.gnd"]["sha256"] != GROUND_SHA or
            receipt["members"]["mapfile.trk"]["sha256"] != TRACK_SHA):
        raise ValueError("The exact prepared older Highland source is required")
    prepared = queued / "prepared"
    for name in (*NATIVE_INPUTS, "classic_ground.json", "source_ground_paint.bin"):
        if pin((prepared / name).read_bytes()) != receipt["prepared"][name]:
            raise ValueError(f"Prepared input differs for {name}")
    with TemporaryDirectory(dir=output.parent, prefix=".legacy-highland-ground-") as scratch:
        stage = Path(scratch) / MAP
        stage.mkdir()
        source = stage / "native-source" / "route"
        for name, info in receipt["members"].items():
            if name.startswith("mapfile.") or name == "config.chump":
                link(queued / "source" / name, source / name, info["sha256"])
        for name in NATIVE_INPUTS:
            link(prepared / name, stage / name, receipt["prepared"][name]["sha256"])
        target = stage / "external-ground-catalogue"
        prepare_ground(SimpleNamespace(source=source, prepared=prepared, assets=assets, output=target),
                       receipt_name="classic_ground.json", installed_only=True)
        placements = verify_paint((prepared / "source_ground_paint.bin").read_bytes(), target)
        bank = read(target / "manifest.json")
        manifest_hash = digest(target / "manifest.json")
        declaration = {
            "id": MAP, "name": receipt["displayName"], "routePreparationOnly98": True,
            "sourceRoute": {"kuid": KUID, "config": "native-source/route"}, "terrain": "terrain.bin",
            "externalGroundCatalogue98": {"manifestSha256": manifest_hash, "sourceGndSha256": GROUND_SHA},
        }
        write(stage / "ground_scene_fragment.json", declaration)
        files = {path.relative_to(stage).as_posix(): digest(path) for path in sorted(stage.rglob("*")) if path.is_file()}
        write(stage / "ground_scene_receipt.json", {
            "schema": "trainzlab-classic-scene-ground/1", "route": MAP, "mapKuid": KUID,
            "preparedInputDigest": receipt["digest"], "groundManifestSha256": manifest_hash,
            "boards": 18, "vertices": bank["vertexCount"], "paintLayersCompared": placements,
            "sameRevisionBindings": len(bank["entries"]),
            "inheritedMaterialBindings": sum(row.get("baseMaterialId") is not None for row in bank["entries"]),
            "supplementalTextureBindings": sum(row.get("baseMaterialId") is None for row in bank["entries"]),
            "textureSizes": bank["sizes"], "members": files,
        })
        stage.rename(output)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("queued", type=Path)
    parser.add_argument("assets", type=Path)
    parser.add_argument("output", type=Path)
    options = parser.parse_args()
    prepare(options.queued, options.assets, options.output)
