"""Pin Highland's original Trackside5 search policy and per-actor coordinates."""

import argparse
from collections import Counter
from pathlib import Path
import struct

from import_local_kuid98 import parse_chump
from prepare_highland_driver_owners98 import MAP, OBS_SHA, ROUTE, TRACK_SHA, check, digest, read, write
from prepare_highland_trackside98 import OWNS
from probe_highland_trs22_pe98 import EXE_SHA, Image


FILE = "track-direction-assets-highland-trs22.json"
SEARCH_LIMIT = 0x08000000
CONSTRUCTOR = 0x1221DBC
TAG = 0x1D6E050
INSTRUCTIONS = {
    CONSTRUCTOR: "48c7830005000044000000",
    0x11B7226: "49c1e81b",
    0x11B722A: "4183e001",
    0x11B722E: "488d15ab4b0201",
    0x11B723A: "e871992d00",
    0x11B7249: "480fbaf21b",
    0x11B724E: "490fbae81b",
    0x11B7255: "4c0f44c2",
    0x11B7259: "4c898300050000",
}


def verify_native(executable):
    image = Image(executable)
    check(image.text(TAG) == "search-limit", "TRS22 Trackside config tag changed")
    for address, expected in INSTRUCTIONS.items():
        expected_bytes = bytes.fromhex(expected)
        offset = image.offset(address)
        check(image.data[offset:offset + len(expected_bytes)] == expected_bytes,
              f"Original TRS22 search-limit instruction changed at {address:#x}")
    at = image.offset(0x11B6FB3)
    displacement, = struct.unpack_from("<i", image.data, at + 1)
    check(image.data[at] == 0xe8 and 0x11B6FB8 + displacement == 0x1221DA0,
          "The exact Trackside constructor no longer calls the flags initializer")
    default, = struct.unpack_from("<I", image.data, image.offset(CONSTRUCTOR) + 7)
    return dict(peSha256=EXE_SHA, tracksideConstructor="0x11b6fa0", baseFlagsInitializer=hex(CONSTRUCTOR),
                tag=hex(TAG), bitUpdate="0x11b7249", mask=SEARCH_LIMIT, defaultFlags=default,
                missingValue=bool(default & SEARCH_LIMIT), instructionBytes={hex(a): b for a, b in INSTRUCTIONS.items()})


def prepare(executable, owners, catalogue, map_dir, output):
    native = verify_native(executable)
    base_receipt = owners / "receipt.json"
    check(digest(base_receipt) == OWNS, "Foreign Highland attachment owner bank")
    source_pin = read(base_receipt)["members"]["source_attachments.json"]
    native_file = map_dir / "source_attachments.json"
    check(digest(native_file) == digest(owners / native_file.name) == source_pin, "Highland attachment bytes changed")
    check(digest(map_dir / "authored_route.trk") == TRACK_SHA, "Highland source track bytes changed")
    receipt = read(catalogue / "receipt.json")
    check(receipt["ownerManifestSha256"] == OWNS and receipt["unresolvedActors"] == 0,
          "Highland navigation needs every source config")
    census_file = catalogue / "trackside-config-census.json"
    check(digest(census_file) == receipt["members"][census_file.name], "Foreign Trackside config census")
    census = read(census_file)
    wanted = [row for row in read(native_file)["instances"] if row["tag"] == "2Ost"]
    classified = {row["recordId"]: row for row in census["resolved"] if row["tag"] == "2Ost"}
    assets = {}
    for key, expected in census["configs"].items():
        config_file = catalogue / "original-configs" / (key.replace(":", "_") + ".chump")
        check(digest(config_file) == expected["configSha256"], "Source CHUMP changed: " + key)
        value = parse_chump(config_file.read_bytes()).get("search-limit")
        check(value is None or type(value) is list and len(value) == 1 and type(value[0]) is int and value[0] in (0, 1),
              "Unsupported Trackside Boolean: " + key)
        limit = native["missingValue"] if value is None else bool(value[0])
        assets[key] = dict(configSha256=expected["configSha256"], sourceValue=value, searchLimit=limit,
                           mask=SEARCH_LIMIT if limit else 0)
    instances = []
    for row in wanted:
        actor = classified[row["recordId"]]
        check((actor["recordOffset"], actor["resolvedHandle"], actor["distanceWord"], actor["facingByte"], actor["frameSha256"]) ==
              (row["recordOffset"], row["resolvedHandle"], row["distanceWord"], row["facingByte"], row["frameSha256"]),
              "Trackside frame or coordinate changed")
        word, = struct.unpack("<I", struct.pack("<f", row["resolvedDistance"]))
        check(word == row["distanceWord"] and bool(row["facingByte"]) is row["resolvedForward"],
              "Trackside decoded facing or position differs from original words")
        instances.append(dict(id=row["recordId"], kuid=row["kuid"], handle=row["resolvedHandle"], distanceBits=word,
                              forward=row["resolvedForward"], role=actor["kind"], mask=assets[row["kuid"]]["mask"]))
    check(len(instances) == len(classified) == 108 and len(assets) == 19 and
          Counter(row["role"] for row in instances) == {"speedboard": 86, "decoration": 2, "trackmark": 2, "trigger": 18},
          "Unexpected Highland Trackside navigation population")
    out = output / "TrainzResources" / "backend" / FILE
    out.parent.mkdir(parents=True)
    write(out, dict(schema="original-track-direction-assets/1", nativeContract=native, assets=assets,
                    maps={MAP: dict(routeKuid=ROUTE, originalTrackSha256=TRACK_SHA, originalObsSha256=OBS_SHA,
                                    attachmentSha256=source_pin, instances=instances)}))
    write(output / "receipt.json", dict(source=FILE, sha256=digest(out), actors=len(instances),
          configs=len(assets), searchLimited=sum(row["mask"] != 0 for row in instances)))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for argument in ("executable", "owners", "catalogue", "map_dir", "output"):
        parser.add_argument(argument, type=Path)
    options = parser.parse_args()
    prepare(options.executable, options.owners, options.catalogue, options.map_dir, options.output)
