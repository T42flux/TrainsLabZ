"""Carry installed open-baseboard textures into a verified private Classic scene."""

import argparse
from pathlib import Path
from tempfile import TemporaryDirectory

from stage_baseboard_edge_textures98 import DIRECTORY, TEXTURES
from stage_highland_scene_preparation98 import link, read, write


def stage(preview, stock, output):
    if output.exists():
        raise FileExistsError("Choose a fresh private renderer fixture")
    receipt = read(preview / "receipt.json")
    if receipt["schema"] != "trainzlab-classic-scene-preview/1" or receipt["privateOnly"] is not True:
        raise ValueError("Expected a verified private Classic scene")

    members = dict(receipt["members"])
    with TemporaryDirectory(dir=output.parent, prefix=".classic-render-") as scratch:
        candidate = Path(scratch) / "fixture"
        assets = candidate / "TrainzResources"
        for name, pin in members.items():
            path = Path(name)
            if path.is_absolute() or path.drive or ".." in path.parts:
                raise ValueError("Invalid private scene member")
            link(preview / "TrainzResources" / path, assets / path, pin)
        for name, pin in TEXTURES.items():
            path = DIRECTORY / name
            link(stock / path, assets / path, pin)
            members[path.as_posix()] = pin
        write(candidate / "receipt.json", {**receipt, "members": members})
        candidate.rename(output)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("preview", type=Path)
    parser.add_argument("stock_resources", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    stage(args.preview.absolute(), args.stock_resources.absolute(), args.output.absolute())
