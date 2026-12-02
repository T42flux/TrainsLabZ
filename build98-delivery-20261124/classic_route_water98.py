"""Bind original Classic water tiles to the matching installed or supplied material."""

import io
import json
import re
import struct

from PIL import Image

from import_local_kuid98 import config_key, label
from stage_prepared_classic_playtest98 import member
from export_water import read_water_geometry


def has_water_header(ground, board_count):
    """A Classic dry board may start immediately after its directory, without an environment block."""
    if ground[:4] not in (b"GND\x0d", b"GND\x0e"):
        return False
    end = 8 + 20 * board_count
    first = min(struct.unpack_from("<I", ground, 8 + 20 * i + 12)[0] for i in range(board_count))
    if first < end + 12:
        return False
    head, version, _ = struct.unpack_from("<III", ground, end)
    return (head == 0xffffffff and version == 1 or
            ground[3] == 13 and head <= 1024 and first == end + 20 + head * 104 + 56)


def installed_material(stock, wire_key):
    material = None
    registry = json.loads((stock / "manifest.json").read_bytes())
    for row in registry["maps"]:
        manifest = member(stock, row["path"])
        declaration = json.loads(manifest.read_bytes()).get("water")
        if not declaration:
            continue
        document = json.loads(member(manifest.parent, declaration["file"]).read_bytes())
        if tuple(document["kuid"]) != wire_key or not document.get("asset"):
            continue
        asset = document["asset"]
        if (document["schema"] != "source-water/1" or declaration["schema"] != document["schema"] or
                declaration["sourceSha256"] != document["sourceSha256"] or
                not re.fullmatch("[0-9a-f]{64}", asset["configSha256"])):
            raise ValueError(f"Invalid installed water declaration in {manifest}")
        opacity = member(manifest.parent, document["opacityFile"]).read_bytes()
        with Image.open(io.BytesIO(opacity)) as image:
            if image.format != "PNG" or image.size != (asset["width"], asset["height"]):
                raise ValueError(f"Installed water opacity differs from its declaration in {manifest}")
            image.verify()
        candidate = asset, document["settings"], opacity
        if material is not None and (material[0]["configSha256"] != asset["configSha256"] or
                                     material[1:] != candidate[1:]):
            raise ValueError(f"Conflicting installed water materials for {label(wire_key)}")
        if material is None:
            material = candidate
    return material


def prepare_water(source, config, stock, target, source_paths, scratch):
    geometry = read_water_geometry(source, allow_classic_pc=True)
    key = tuple(geometry["kuid"])
    if "water" in config and config_key(config["water"]) != key:
        raise ValueError(f"Map config and GND name different water materials for {label(key)}")
    material = None
    if source_paths:
        from classic_route_water_source98 import local_water_material
        material = local_water_material(source_paths, key, scratch)
    if material is None:
        material = installed_material(stock, key)
    if material is None:
        raise ValueError(f"Missing exact water material {label(key)}")
    asset, settings, opacity = material
    geometry.update(asset=asset, settings=settings, opacityFile="water_opacity.png")
    (target / geometry["opacityFile"]).write_bytes(opacity)
    (target / "water.json").write_text(json.dumps(geometry, indent=2) + "\n", encoding="utf-8")
    return dict(file="water.json", schema=geometry["schema"], sourceSha256=geometry["sourceSha256"],
                cellCount=geometry["cellCount"])
