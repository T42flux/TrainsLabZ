"""Append the older Highland primary lever windows from the exact OBS9 bank."""

import argparse
from collections import Counter
from pathlib import Path
import struct
from tempfile import TemporaryDirectory

from native_attachments import records, special_scenery, track_coordinate
from stage_highland_scene_preparation98 import digest, link, read, write


MAP = "highland-valley-industries-legacy"
KUID = "946830:100004:0"
OBS = "68bac08a2ffefd256d4578838122b23c55aafcda0a75a32fd8119b19d2ccfd38"
RANGES = "backend/junction-trigger-ranges83.json"
STOCK_RANGES = "e9899277b977eb199a848368b5e9fc95428ff35af49dd13f43047b3b82163cd6"
MAP_MEMBERS = ("source_attachments.json", "trackside_scripts.json", "authored_route.trk")


def word(value):
    return struct.unpack("<I", struct.pack("<f", value))[0]


def stage(preview, output):
    if output.exists():
        raise FileExistsError("Choose a fresh junction window fixture")
    receipt = read(preview / "receipt.json")
    members = dict(receipt["members"])
    if receipt["privateOnly"] is not True or receipt["route"] != MAP or receipt["mapKuid"] != KUID or members[RANGES] != STOCK_RANGES:
        raise ValueError("Expected the exact private older Highland fixture and stock range catalogue")

    source = preview / "TrainzResources"
    relative = Path("maps") / MAP
    directory = source / relative
    obs = directory / "native-source/route/mapfile.obs"
    if digest(obs) != OBS or digest(source / RANGES) != STOCK_RANGES:
        raise ValueError("The original OBS or stock junction range input differs")
    blob = obs.read_bytes()
    wanted = {row["recordOffset"]: row for row in read(directory / "source_attachments.json")["instances"] if row["tag"] == "bOnj"}
    windows = []
    for offset, tag, end in records(blob):
        if tag != b"bOnj":
            continue
        original = special_scenery(blob, offset, tag, end)
        saved = track_coordinate(blob, original, end)
        actual = wanted.pop(offset)
        range_words = saved["legacyRangeWords"]
        if (not saved["legacy"] or len(range_words) != 2 or original["kuid"] != actual["kuid"] or
            (saved["handle"], word(saved["distance"]), saved["forward"]) !=
            (actual["resolvedHandle"], word(actual["resolvedDistance"]), actual["resolvedForward"])):
            raise ValueError(f"The original junction window differs from its attached route owner at {offset}")
        windows.append(dict(kuid=original["kuid"], recordOffset=offset, sourceHandle=saved["handle"],
                            sourceDistanceBits=word(saved["distance"]), forward=saved["forward"], rangeWords=range_words))
    word_counts = Counter(tuple(row["rangeWords"]) for row in windows)
    if wanted or len(windows) != 71 or word_counts != {(1092616192, 1125515264): 70, (1092616192, 1101004800): 1}:
        raise ValueError("The original junction window census differs")
    data = read(source / RANGES)
    if data["schema"] != "original-map-junction-trigger-ranges/1" or MAP in data["maps"]:
        raise ValueError("Unexpected stock junction window catalogue")
    data["maps"][MAP] = dict(inputs={name: members[(relative / name).as_posix()] for name in MAP_MEMBERS},
                             rows=windows, unadmitted=[])

    with TemporaryDirectory(dir=output.parent, prefix=".older-highland-junction-windows-") as scratch:
        candidate = Path(scratch) / "scene"
        assets = candidate / "TrainzResources"
        for name, pin in members.items():
            if name != RANGES:
                link(source / name, assets / name, pin)
        write(assets / RANGES, data)
        members[RANGES] = digest(assets / RANGES)
        write(candidate / "receipt.json", {**receipt, "members": members, "originalJunctionWindows": len(windows)})
        candidate.rename(output)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("preview", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    stage(args.preview.absolute(), args.output.absolute())
