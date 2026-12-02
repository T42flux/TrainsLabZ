"""Author two independent Classic bridge decks with exact carried-track lane declarations."""

import argparse
import json
from pathlib import Path
import shutil
import struct

from check_classic_source_ground_textures98 import archive, envelope, field, native_key, native_text
from import_local_kuid98 import source_folder
from make_classic_scenery_inbox_fixture98 import key, sha
from make_classic_spline_intake_fixture98 import RAIL, binary_config, deck, filenames, integer, mesh, number, owner, rail, textures


SINGLE, DOUBLE = 196451, 196452
NAMES = {SINGLE: "Fixture Amber Creek Span", DOUBLE: "Fixture Jade Terrace Span"}
PERIOD = {SINGLE: 12.0, DOUBLE: 16.0}
HEIGHT = {SINGLE: 0.0, DOUBLE: 2.5}
OFFSETS = {SINGLE: [0.0, 2.25], DOUBLE: [-3.25, -0.0, 4.5]}
DIRECTIONS = {SINGLE: [0, 1], DOUBLE: [1, 1, 0]}


def bridge_bundle(content, offsets=None, flags=None):
    authored = native_key("kuid", content) + native_text("kind", "bridge") + native_text("username", NAMES[content])
    authored += native_text("type", "Bridges") + integer("istrack", 1) + native_text("asset-filename", "parts/deck")
    authored += number("length", PERIOD[content]) + number("height", HEIGHT[content]) + native_key("bridgetrack", RAIL)
    values = OFFSETS[content] if offsets is None else offsets
    authored += field("trackoffsets", 2, struct.pack(f"<{len(values)}f", *values))
    values = DIRECTIONS[content] if flags is None else flags
    authored += field("trackdirections", 1, struct.pack(f"<{len(values)}i", *values))
    return envelope(authored)


def bridge(root, content, as_text):
    directory = owner(root, content)
    if as_text:
        track = ":".join(map(str, key(RAIL)))
        identity = ":".join(map(str, key(content)))
        offsets = ", ".join(map(str, OFFSETS[content]))
        directions = ", ".join(map(str, DIRECTIONS[content]))
        config = f'''kuid <kuid2:{identity}>
kind "bridge"
username "{NAMES[content]}"
type "Bridges"
istrack 1
asset-filename "parts/deck"
length {PERIOD[content]}
height {HEIGHT[content]}
bridgetrack <kuid2:{track}>
trackoffsets {offsets}
trackdirections {directions}
'''
        (directory / "config.txt").write_text(config, encoding="utf-8")
    else:
        (directory / "config.chump").write_bytes(bridge_bundle(content))
    single = content == SINGLE
    minimum, maximum = (-1.0, 4.75) if single else (-6.0, 6.75)
    color = (1., .75, .4375) if single else (.4375, 1., .75)
    swatches = [(232, 183, 49), (234, 112, 44)] if single else [(43, 178, 99), (54, 215, 155)]
    deck_rows = [deck("painted bridge floor", color, minimum, maximum, PERIOD[content], -.125, -.125),
                 deck("outer bridge cap", color, minimum, minimum + .375, PERIOD[content], .5, .5),
                 deck("inner bridge cap", color, maximum - .375, maximum, PERIOD[content], .5, .5)]
    mesh(directory / "parts/deck.im", deck_rows, "deck")
    textures(directory / "parts", "deck", swatches)
    return directory


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    root = args.output.resolve()
    root.mkdir()
    loose = root / "authored-owners"
    rail(loose)
    bridge(loose, SINGLE, as_text=True)
    bridge(loose, DOUBLE, as_text=False)

    packed = root / "archive-owners"
    shutil.copytree(loose, packed, ignore=shutil.ignore_patterns("config.txt"))
    rail_attributes = integer("istrack", 1) + number("length", 8.) + native_text("asset-filename", "rail")
    rail_attributes += integer("upright", 1) + integer("is_silent", 1)
    (packed / source_folder(key(RAIL)) / "config.chump").write_bytes(binary_config(RAIL, rail_attributes))
    (packed / source_folder(key(SINGLE)) / "config.chump").write_bytes(bridge_bundle(SINGLE))
    good = root / "bridges-and-carried-rail.cdp2"
    good.write_bytes(archive(packed, 2))

    malformed = root / "nonfinite-archive-owners"
    shutil.copytree(packed, malformed)
    (malformed / source_folder(key(DOUBLE)) / "config.chump").write_bytes(bridge_bundle(DOUBLE, [float("nan"), 4.5]))
    bad = root / "bridges-nonfinite-lane.cdp2"
    bad.write_bytes(archive(malformed, 2))
    expected = dict(author="TrainzLab independent test fixture", carried=":".join(map(str, key(RAIL))),
                    bridges=[dict(kuid=":".join(map(str, key(content))), name=NAMES[content],
                                  height=HEIGHT[content], length=PERIOD[content],
                                  offsets=[offset for offset in OFFSETS[content] if offset != 0.0],
                                  directions=[direction > 0 for offset, direction in zip(OFFSETS[content], DIRECTIONS[content])
                                              if offset != 0.0]) for content in [SINGLE, DOUBLE]],
                    looseHashes=filenames(loose), archives={good.name: sha(good.read_bytes()), bad.name: sha(bad.read_bytes())})
    (root / "fixture.json").write_text(json.dumps(expected, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
