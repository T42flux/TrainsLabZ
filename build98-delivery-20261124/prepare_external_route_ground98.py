"""Bind extracted Classic route paint to verified installed or local CDP textures."""

import argparse
from collections import Counter
from hashlib import sha256
import io
import json
from pathlib import Path
import re
import struct
import tempfile

from PIL import Image

from import_local_kuid98 import Conversion, authored_ground, label, reparse, rights_restricted, scan_cdp, write_json
from plan_official_route_bindings98 import dependency_heads
from prepare_classic_route_ground98 import COL_OFF, GRID, USABLE, source_boards
from chump_read import decode_kuid, parse_chump

CLASSIC_GRID_REQUEST = "-25:1115:127"
STOCK_GRID = "-1:6270:127"
CLASSIC_GRID_REASON = "classic-grid-stock-fallback"
# Decoded original Base.ja hash-66/kuid _1 6270/grid.texture pixels.
STOCK_GRID_RGBA_SHA256 = "d54da73fe0a38fd09d1dc310eaf8807117505a0eb61d10a137c28a77b29d41a8"


def digest(data):
    return sha256(data).hexdigest()


def member(data):
    return {"bytes": len(data), "sha256": digest(data)}


def read(path):
    return json.loads(path.read_bytes())


def wire(content, packed):
    return label(decode_kuid(struct.pack("<II", packed, content)))


def installed_ground(assets):
    base = read(assets / "maps/new-route/manifest.json")["ground"]["availablePalette97f1"]
    catalogue = assets / "catalog"
    supplemental = catalogue / "surveyor-paint98"
    shared = read(supplemental / "manifest.json")["entries"]
    materials = read(catalogue / "manifest.json")["materials"]
    entries = {}
    for row in base:
        key = wire(row["content"], row["packed"])
        index = row["materialId"]
        texture = row["texture"]
        if (materials[index]["texture"] != texture or not re.fullmatch(r"textures/tex_\d+\.png", texture)):
            raise ValueError(f"Installed ground binding changed: {key}")
        entries[key] = (texture, catalogue / texture, index)
    for row in shared:
        texture = row.get("texture")
        if texture:
            if not re.fullmatch(r"addons/textures/[0-9a-f]{64}\.png", texture):
                raise ValueError("Unsupported installed paint member path")
            entries.setdefault(wire(row["content"], row["packed"]),
                               (texture, supplemental / texture.removeprefix("addons/"), None))
    return entries


def classic_grid_binding(requested, installed, exact_sources):
    if (CLASSIC_GRID_REQUEST in requested and CLASSIC_GRID_REQUEST not in installed
            and CLASSIC_GRID_REQUEST not in exact_sources and STOCK_GRID in installed
            and installed[STOCK_GRID][2] is not None):
        return {CLASSIC_GRID_REQUEST: STOCK_GRID}
    return {}


def verify_classic_grid(assets, installed):
    texture, png, index = installed[STOCK_GRID]
    material = read(assets / "catalog/manifest.json")["materials"][index]
    with Image.open(png) as image:
        if (material["name"] != "ground.6270_grid" or material["texture"] != texture
                or image.format != "PNG" or image.size != (128, 128)
                or digest(image.convert("RGBA").tobytes()) != STOCK_GRID_RGBA_SHA256):
            raise ValueError("Installed Classic Grid differs from the verified stock paint")


def route_bindings(options, keys, route, source_hash):
    if options.bindings:
        match = read(options.bindings)
        if match["route"] != route or match["hashes"]["mapfile.gnd"] != source_hash:
            raise ValueError("Ground and authorised route binding plan select different sources")
        return {row["wireKuid"]: row.get("bindingKuid") for row in match["resources"] if row["groundBoardUses"]}
    index = dependency_heads(options.dependencies.read_bytes())
    result = {}
    for key in keys:
        decoded = tuple(map(int, key.split(":")))
        matches = [value for value in index.get(decoded[:2], ()) if value[2] >= decoded[2]]
        if len(matches) != 1:
            raise ValueError(f"No single official dependency for ground key {key}")
        result[key] = label(matches[0])
    return result


def cdp_sources(required, options):
    closure = read(options.closure)["rows"]
    chosen = {}
    for row in closure:
        for dependency in row["dependencies"]:
            if dependency["kuid"] not in required or dependency.get("status") != "exact-local-config":
                continue
            locator = Path(dependency["selected"])
            if locator.suffix.lower() in (".cdp", ".cdp2"):
                chosen.setdefault(dependency["kuid"], set()).add(locator)
    packages = {}
    for row in read(options.approved / "receipt.json")["exports"]:
        if row["exit"] != 0 or not re.fullmatch(r"approved-dependencies-\d+\.cdp", row["file"]):
            raise ValueError("Cannot consume an unsuccessful authorised CDP export")
        packages[options.approved / row["file"]] = row["sha256"]
    for key, paths in chosen.items():
        if len(paths) != 1:
            raise ValueError(f"Conflicting exact CDPs in the retained source audit: {key}")
        packages.setdefault(next(iter(paths)), None)

    results = {}
    for path, expected in packages.items():
        if reparse(path) or not path.is_file() or not 0 < path.stat().st_size <= 128 * 1024 * 1024:
            raise ValueError(f"Invalid local CDP source: {path}")
        actual = digest(path.read_bytes())
        if expected and actual != expected:
            raise ValueError(f"Approved CDP source hash differs: {path}")
        faults = []
        for source in scan_cdp(path, faults):
            key = label(source.key)
            if key not in required or (expected is None and path not in chosen.get(key, ())):
                continue
            if key in results or source.kind != "groundtexture":
                raise ValueError(f"Ambiguous or non-ground resource: {key}")
            if rights_restricted(source.config):
                raise ValueError(f"Ground resource has a restricted source: {key}")
            results[key] = source, actual
        if faults:
            raise ValueError(f"Unreadable approved CDP: {path}: {faults[0]}")
    if missing := required - results.keys():
        raise ValueError(f"Missing actual source ground texture: {sorted(missing)}")
    return results


def inspect_png(data):
    with Image.open(io.BytesIO(data)) as image:
        if image.format != "PNG" or any(d < 1 or d > 4096 for d in image.size):
            raise ValueError("Unsupported external terrain image")
        return list(image.size)


def preserve_image(path, png, images):
    if not re.fullmatch(r"addons/textures/[0-9a-f]{64}\.png", path) or Path(path).stem != digest(png):
        raise ValueError("Ground PNG path does not match its bytes")
    images.setdefault(path.removeprefix("addons/"), png)
    return {"texture": path, "dimensions": inspect_png(png), **member(png)}


def prepare_cdp_texture(source, source_hash, directory, images):
    source.extract(directory)
    conversion = Conversion(directory)
    config = source.config
    variants = {}
    for season, row in config.get("texture-variants", {}).items():
        if not season.isdecimal() or not isinstance(row, dict) or "diffuse-texture" not in row:
            raise ValueError(f"Unsupported ground texture variant for {label(source.key)}")
        variant = {}
        for role, file in row.items():
            if role not in ("diffuse-texture", "normal-texture", "parameters-texture"):
                raise ValueError(f"Unsupported texture role {role}")
            variant[role] = conversion.texture(file)
        variants[season] = variant
    diffuse = variants["0"]["diffuse-texture"] if variants else authored_ground(conversion, config)
    texture_members = {
        "addons/textures/" + name: preserve_image("addons/textures/" + name, image, images)
        for name, image in conversion.images.items()
    }
    source_config = (directory / "config.chump").read_bytes()
    return dict(name=source.name, diffuse=texture_members[diffuse], variants=variants,
                selector=config.get("season-selector"), cdp={
                    "path": str(source.origin), "sha256": source_hash, "configSha256": digest(source_config)},
                decodedTextures=texture_members)


def export_ground(boards, palette, indices):
    ground = bytearray(b"TLGT" + struct.pack("<IH", 1, len(palette)))
    layers = bytearray(b"TLGL" + struct.pack("<II", 1, len(boards) * USABLE ** 2))
    for name in palette:
        value = name.encode()
        ground.extend(struct.pack("<I", len(value)) + value)
    counts = Counter()
    for board in boards:
        for y in range(COL_OFF, COL_OFF + USABLE):
            for x in range(COL_OFF, COL_OFF + USABLE):
                paint = board.paint[y * GRID + x]
                key = lambda slot: label(board.palette[slot])
                strongest = max(paint, key=lambda record: (record[1], -record[0]))
                ground.extend(struct.pack("<H", indices[key(strongest[0])]))
                layers.append(len(paint))
                for slot, weight, rotation in paint:
                    resource = key(slot)
                    layers.extend(struct.pack("<HBB", indices[resource], weight, rotation))
                    counts[resource] += 1
    return bytes(ground), bytes(layers), counts


def prepare(options, *, receipt_name="receipt.json", installed_only=False, exact_sources=None,
            classic_grid_fallback=False):
    original = read(options.prepared / receipt_name)
    _, boards, hashes = source_boards(options.source)
    if hashes != original["sourceHashes"]:
        raise ValueError("Prepared route geometry and source terrain differ")
    source_hash = hashes["mapfile.gnd"]
    # The original route config supplies the identity, not the output directory name.
    from import_local_kuid98 import config_key
    route = label(config_key(parse_chump((options.source / "config.chump").read_bytes())["kuid"]))
    requested = original["paintResources"]
    installed = installed_ground(options.assets)
    fallback = classic_grid_binding(requested, installed, exact_sources or {}) if classic_grid_fallback else {}
    if fallback:
        verify_classic_grid(options.assets, installed)
    missing = requested.keys() - installed.keys() - fallback.keys()
    if installed_only and missing:
        raise ValueError(f"No exact installed ground texture for {sorted(missing)}")
    if exact_sources is not None:
        if unresolved := missing - exact_sources.keys():
            raise ValueError(f"No exact local ground texture for {sorted(unresolved)}")
        official = {key: key for key in missing}
    else:
        official = {} if installed_only else route_bindings(options, missing, route, source_hash)
    selected = {}
    for raw in requested:
        alternate = official.get(raw) or fallback.get(raw)
        selected[raw] = raw if raw in installed else alternate
        if selected[raw] is None:
            raise ValueError(f"Unbound authored ground texture: {raw}")
    required = set(selected.values()) - installed.keys()
    cdp = exact_sources if exact_sources is not None else ({} if installed_only else cdp_sources(required, options))
    entries, images = [], {}
    bindings_by_resource = {}
    with tempfile.TemporaryDirectory(dir=options.output.parent, prefix=".ground-source-") as temp:
        for raw, binding in selected.items():
            info = bindings_by_resource.get(binding)
            if info is None:
                if binding in installed:
                    path, png, material = installed[binding]
                    data = png.read_bytes()
                    diffuse = ({"texture": path, "dimensions": inspect_png(data), **member(data)}
                               if material is not None else preserve_image(path, data, images))
                    info = dict(name=binding, diffuse=diffuse, baseMaterialId=material)
                else:
                    source, source_hash_entry = cdp[binding]
                    info = prepare_cdp_texture(source, source_hash_entry, Path(temp) / binding.replace(":", "_"), images)
                bindings_by_resource[binding] = info
            reason = {"bindingReason": CLASSIC_GRID_REASON} if raw in fallback else {}
            entries.append(dict(wireKuid=raw, bindingKuid=binding, **reason, **info))

    # A stable slot per raw KUID keeps existing GND paint identities distinct across
    # revision aliases, including when two source textures use the same PNG.
    palette = [entry["diffuse"]["texture"] for entry in entries]
    slots = {entry["wireKuid"]: index for index, entry in enumerate(entries)}
    ground, layers, counts = export_ground(boards, palette, slots)
    if counts != requested or len(palette) != len(requested) or len(palette) > 250:
        raise ValueError("Prepared runtime ground paint coverage differs from the actual route")
    size_groups = {tuple(entry["diffuse"]["dimensions"]) for entry in entries}
    if len(size_groups) > 2:
        raise ValueError(f"Current renderer cannot admit {sorted(size_groups)}")
    receipt = dict(schema="trainzlab-external-route-ground/1", routeKuid=route,
                   sourceGndSha256=source_hash, sourceHashes=hashes, vertexCount=original["vertexCount"],
                   ground=dict(file="ground.bin", layersFile="ground_layers.bin", palette=palette),
                   sizes=sorted(size_groups), entries=entries,
                   tileFiles={"ground.bin": member(ground), "ground_layers.bin": member(layers)})
    options.output.mkdir()
    (options.output / "textures").mkdir()
    for name, data in images.items():
        (options.output / name).write_bytes(data)
    (options.output / "ground.bin").write_bytes(ground)
    (options.output / "ground_layers.bin").write_bytes(layers)
    write_json(options.output / "manifest.json", receipt)
    print(f"{route}: {len(entries)} bound KUIDs, {len(images)} additional PNGs, "
          f"{original['vertexCount']} vertices, {sorted(size_groups)}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("prepared", type=Path)
    parser.add_argument("assets", type=Path)
    parser.add_argument("approved", type=Path)
    parser.add_argument("closure", type=Path)
    parser.add_argument("output", type=Path)
    plan = parser.add_mutually_exclusive_group(required=True)
    plan.add_argument("--bindings", type=Path)
    plan.add_argument("--dependencies", type=Path)
    prepare(parser.parse_args())


if __name__ == "__main__":
    main()
