"""Verify and install the imported Map-board overlay into its private route fixture."""

import argparse
from hashlib import sha256
from pathlib import Path
import struct

from prepare_external_native_map_terrain98 import SOURCES, exact
from stage_highland_scene_preparation98 import digest, link, read, write


def verify(prepared, map_dir):
    slug = map_dir.name
    route, gnd_sha, bank_sha, version, count = SOURCES[slug]
    manifest = read(map_dir / "manifest.json")
    if manifest["id"] != slug or manifest["sourceRoute"]["kuid"] != route or manifest["routePreparationOnly98"] is not True:
        raise ValueError("Map board admission requires the exact private source route")
    report = read(prepared / "receipt.json")
    exact(prepared / "native_map_terrain.json", report["manifestSha256"])
    exact(map_dir / "external-ground-catalogue/manifest.json", bank_sha)
    bank = read(prepared / "native_map_terrain.json")
    if (bank["mapId"], bank["routeKuid"], bank["sourceGndVersion"], bank["sourceGndSha256"], bank["sourceGroundBankSha256"]) != (slug, route, version, gnd_sha, bank_sha):
        raise ValueError("The Map tiles do not belong to the fixture's original Classic ground")
    for name, pin in bank["sourceHashes"].items():
        if Path(name).name != name:
            raise ValueError("Invalid original GND member path")
        exact(map_dir / "native-source/route" / name, pin)

    # Read the independent retained native terrain carrier, which has each
    # saved 76×76 binary32 tile by its original signed sector coordinates.
    pin = read(map_dir / "authored_terrain.json")
    native_path = map_dir / "authored_terrain.bin"
    exact(native_path, pin["sha256"])
    native = native_path.read_bytes()
    if native[:8] != b"NTH1\x01\0\0\0" or native[8:40].hex() != gnd_sha or struct.unpack_from("<I", native, 72)[0] != count:
        raise ValueError("The fixture's native terrain carrier differs")
    tile_bytes = 76 * 76 * 4
    heights = {}
    for index in range(count):
        at = 76 + index * (4 + tile_bytes)
        coordinates = struct.unpack_from("<hh", native, at)
        heights[coordinates] = sha256(native[at + 4:at + 4 + tile_bytes]).hexdigest()
    if len(native) != 76 + count * (4 + tile_bytes) or len(heights) != count:
        raise ValueError("Invalid independent native board population")

    expected_sizes = {"boardCount": count, "rgbBytes": count * 64 * 64 * 3}
    if any(report[key] != size for key, size in expected_sizes.items()) or len(report["members"]) != count:
        raise ValueError("The prepared Map board population differs")
    observed = set()
    for board in bank["boards"]:
        key = (board["h"], board["v"])
        member = f"native_map_terrain/board_{key[0]}_{key[1]}.rgb"
        rgb = (prepared / member).read_bytes()
        if (len(rgb) != 64 * 64 * 3 or not any(rgb) or board["file"] != member or key in observed or
                heights.get(key) != board["sourceHeightSha256"] or sha256(rgb).hexdigest() != board["rgbSha256"] or
                report["members"].get(member) != board["rgbSha256"]):
            raise ValueError("An imported Map tile differs from its original sector or shas")
        observed.add(key)
    if observed != set(heights):
        raise ValueError("The Map tile index omitted one of its original boards")
    return dict(report, groundCarrierSha256=pin["sha256"], matchedSourceHeightWords=count * 76 * 76,
                offlineFileAdmission=True, publicRegistration=False)


def install(prepared, map_dir):
    evidence = verify(prepared, map_dir)
    destination = map_dir / "native_map_terrain.json"
    if destination.exists() or (map_dir / "native_map_terrain").exists():
        raise FileExistsError("Choose a private map without another Map board overlay")
    for name, pin in evidence["members"].items():
        link(prepared / name, map_dir / name, expected=pin)
    link(prepared / "native_map_terrain.json", destination, expected=evidence["manifestSha256"])
    return evidence


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("prepared", type=Path)
    parser.add_argument("private_map", type=Path)
    parser.add_argument("receipt", type=Path)
    parser.add_argument("--install", action="store_true")
    args = parser.parse_args()
    write(args.receipt, (install if args.install else verify)(args.prepared, args.private_map))
