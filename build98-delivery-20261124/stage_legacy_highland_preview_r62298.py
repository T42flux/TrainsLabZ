"""Assemble the private terrain, spline and water preview of older Highland."""

import argparse
import math
from pathlib import Path
import struct
from tempfile import TemporaryDirectory

from import_local_kuid98 import config_key, label, parse_chump
from normalize_local_route_obs98 import packed_kuid
from prepare_classic_route_ground98 import parse_gnd
from prepare_legacy_highland_ground_r62298 import GROUND_SHA, KUID, MAP, TRACK_SHA
from stage_highland_scene_preparation98 import WATER_CONFIG_SHA, WATER_OPACITY_SHA, digest, link, read, write
from stage_northbay_scene98 import EMPTY_ADAPTERS


def stage_water(source, assets, target):
    path = source / "mapfile.gnd"
    blob = path.read_bytes()
    version, sections, _ = parse_gnd(path)
    header = 8 + len(sections) * 20
    sentinel, table_version, keys = struct.unpack_from("<III", blob, header)
    color_at = header + 28 + 104 * keys + 16
    if (version, len(sections), sentinel, table_version, keys) != (14, 18, 0xffffffff, 1, 7) or (
            color_at + 24 != min(board.vertex_offset for board in sections)):
        raise ValueError("Unexpected older Highland diurnal or Classic board framing")
    colors = struct.unpack_from("<4f", blob, color_at)
    water = packed_kuid(*struct.unpack_from("<2I", blob, color_at + 16))
    cfg = parse_chump((source / "config.chump").read_bytes())
    if label(config_key(cfg["water"])) != water or water != "-1:6342:127" or any(
            not math.isfinite(channel) or not 0 <= channel <= 1 for channel in colors):
        raise ValueError("GND14 water color or KUID differs from the original config")
    stock = assets / "maps" / "outback-australia"
    inherited = read(stock / "water.json")
    if (inherited["kuid"] != [-1, 6342, 127] or inherited["asset"]["configSha256"] != WATER_CONFIG_SHA or
            inherited["opacityFile"] != "water_opacity.png"):
        raise ValueError("Installed original Highland water material differs")
    cells, positions = [], set()
    for board in sections:
        for cell in board.water:
            position = (board.origin_h, board.origin_v, cell["h"], cell["v"])
            if (position in positions or not 0 <= cell["h"] < 36 or not 0 <= cell["v"] < 36 or
                    not math.isfinite(cell["height"])):
                raise ValueError("Invalid or repeated original water cell")
            positions.add(position)
            cells.append(dict(boardH=board.origin_h, boardV=board.origin_v, **cell))
    if len(cells) != 3102:
        raise ValueError("Unexpected older Highland water cell population")
    link(stock / "water_opacity.png", target / "water_opacity.png", WATER_OPACITY_SHA)
    declaration = dict(file="water.json", schema="source-water/1", sourceSha256=GROUND_SHA, cellCount=len(cells))
    write(target / "water.json", dict(
        schema=declaration["schema"], sourceSha256=GROUND_SHA, gndVersion=version,
        colorOffset=color_at, color=list(colors), kuid=inherited["kuid"], tileMetres=20, boardMetres=720,
        cellCount=len(cells), cells=cells, settings=inherited["settings"],
        opacityFile=inherited["opacityFile"], asset=inherited["asset"],
    ))
    return declaration


def stage(ground, track, stock, output):
    if output.exists():
        raise FileExistsError("Choose a new preview destination")
    ground_receipt = read(ground / "ground_scene_receipt.json")
    track_receipt = read(track / "track_scene_receipt.json")
    registry = read(stock / "manifest.json")
    if (ground_receipt["mapKuid"] != KUID or track_receipt["mapKuid"] != KUID or
            track_receipt["authoredTrackSha256"] != TRACK_SHA or
            any(row["id"] == MAP for row in registry["maps"])):
        raise ValueError("Preview requires distinct older Highland components and the unchanged stock registry")
    with TemporaryDirectory(dir=output.parent, prefix=".legacy-highland-preview-") as scratch:
        root = Path(scratch) / "preview"
        assets = root / "TrainzResources"
        target = assets / "maps" / MAP
        for directory, receipt, fragment in (
                (ground, ground_receipt, "ground_scene_fragment.json"), (track, track_receipt, "track_scene_fragment.json")):
            for relative, expected in receipt["members"].items():
                if relative == fragment:
                    if digest(directory / relative) != expected:
                        raise ValueError("Scene manifest fragment changed")
                    continue
                link(directory / relative, target / relative, expected)

        blank = stock / "maps" / "new-route"
        for name, sha in EMPTY_ADAPTERS.items():
            link(blank / name, target / name, sha)
        physics = "physics/physics_catalog.json"
        link(stock / physics, assets / physics, digest(stock / physics))
        water = stage_water(target / "native-source" / "route", stock, target)
        original_hashes = {path.name: digest(path) for path in (target / "native-source" / "route").iterdir()}
        omissions = ["scene object meshes and executable actor owners", "Daylight vehicles", "typed player session"]
        template = read(blank / "manifest.json")
        manifest = {**read(ground / "ground_scene_fragment.json"), **read(track / "track_scene_fragment.json"),
                    "water": water, "trackMaterials": template["trackMaterials"], "structures": template["structures"],
                    "scenery": "scenery.bin", "consists": "consists.bin",
                    "bridges": "bridges.bin", "portals": "portals.bin"}
        write(target / "manifest.json", manifest)
        write(target / "import_coverage.json", {
            "schema": "import-coverage/1", "status": "private-partial-preview", "route": KUID,
            "sourceHashes": original_hashes, "omittedOwners": omissions,
        })
        write(assets / "manifest.json", {
            "version": 2, "defaultMap": MAP, "catalog": (stock / registry["catalog"]).resolve().as_posix(),
            "maps": [{"id": MAP, "path": f"maps/{MAP}/manifest.json"}],
        })
        files = {path.relative_to(assets).as_posix(): digest(path) for path in sorted(assets.rglob("*")) if path.is_file()}
        write(root / "receipt.json", {
            "schema": "trainzlab-classic-scene-preview/1", "route": MAP, "mapKuid": KUID,
            "sourcePreparationDigest": ground_receipt["preparedInputDigest"],
            "stockManifestSha256": digest(stock / "manifest.json"), "renderers": ["ground", "splines", "water"],
            "privateOnly": True, "omittedOwners": omissions,
            "waterCells": water["cellCount"], "members": files,
        })
        root.rename(output)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("ground", "track", "stock", "output"):
        parser.add_argument(name, type=Path)
    options = parser.parse_args()
    stage(options.ground, options.track, options.stock, options.output)
