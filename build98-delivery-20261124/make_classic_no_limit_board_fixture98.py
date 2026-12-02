"""Author passive no-limit Track Objects and precise old crossing-tag refusal controls."""

import argparse
from pathlib import Path
import shutil

from make_classic_raw_trackside_fixture98 import (
    USER, REVISION, SPEED, SPEED_WORD, archive, envelope, field, native_text, number, source_folder,
)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("base", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    args.output.mkdir()
    source = args.base / "binary"
    speed = number("speedlimit", SPEED_WORD)
    marker = field("___", 5, b"")
    trigger = number("trigger", 1, 1)
    visibility = number("surveyor-only", 1, 1)
    variants = (
        ("plain", b"", b""),
        ("old-separator", b"", marker),
        ("active-trigger", b"", marker + trigger),
        ("nonempty-separator", b"", field("___", 5, b"\x01")),
        ("wrong-separator-kind", b"", field("___", 4, b"")),
        ("surveyor-only", speed, visibility),
    )
    for label, restriction, metadata in variants:
        tree = args.output / label
        shutil.copytree(source, tree)
        config = tree / source_folder((USER, SPEED, REVISION)) / "config.chump"
        before = config.read_bytes()[16:]
        old_name = native_text("username", "Test Yard Limit Board")
        assert before.count(old_name) == 1 and before.count(speed) == 1
        after = before.replace(old_name, native_text("username", "Authored Crossing Board")).replace(speed, restriction)
        config.write_bytes(envelope(after + metadata))
        (args.output / (label + ".cdp2")).write_bytes(archive(tree, 2))


if __name__ == "__main__":
    main()
