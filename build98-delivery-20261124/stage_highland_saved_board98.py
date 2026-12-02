"""Pin the exact Highland board inputs in a fresh private fixture."""

import argparse
import os
from pathlib import Path

from stage_highland_scene_preparation98 import digest, read, write
from stage_inherited_candidate98 import walk_stage


MAP = Path("maps/highland-valley-industries-trs22")
DESCRIPTOR = MAP / "surveyor-content.json"
DESCRIPTOR_SHA = "9e1a46545fdce08248517b042e7288536c4c164963bc4c06fcc42fec38ec369c"
BOARD_PINS = {
    MAP / "manifest.json": "642ba5e5b7ff9c33948a833a014a44c9c24be166971ec475813709ab94b8a60b",
    MAP / "terrain.bin": "11cd06a04cb4fab0fb2e91260dcc73854734ef0b5ab0134964921946c5becffe",
    MAP / "sessions/steaming-chips/entry.json": "81b2b5709a0bf41a7a53248239239761f9201ee5d8f6bde16dc18b93751dfc4e",
}


def stage(base, destination):
    if destination.exists() or destination.parent.resolve() != base.parent.parent.resolve():
        raise ValueError("Use a fresh sibling of the verified private two-route fixture")
    if digest(base / DESCRIPTOR) != DESCRIPTOR_SHA:
        raise ValueError("The original Highland board descriptor changed")
    descriptor = read(base / DESCRIPTOR)
    previous = {row["path"] for row in descriptor["files"]}
    for path, sha in BOARD_PINS.items():
        if path.as_posix() in previous or digest(base / path) != sha:
            raise ValueError(f"Invalid or duplicated Highland board dependency: {path}")
        descriptor["files"].append({"path": path.as_posix(), "sha256": sha})
    descriptor["files"].sort(key=lambda row: row["path"])
    target = destination / "TrainzResources"
    target.mkdir(parents=True)
    for source, relative, _, files in walk_stage(base):
        parent = target / relative
        parent.mkdir(exist_ok=True)
        for name in files:
            if relative / name != DESCRIPTOR:
                os.link(source / name, parent / name)
    write(target / DESCRIPTOR, descriptor)
    write(destination / "receipt.json", {
        "schema": "trainzlab-highland-saved-board-review-fixture/1",
        "baseDescriptorSha256": DESCRIPTOR_SHA,
        "descriptorSha256": digest(target / DESCRIPTOR),
        "boardPins": {path.as_posix(): sha for path, sha in BOARD_PINS.items()},
    })


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("base", type=Path)
    parser.add_argument("destination", type=Path)
    stage(**vars(parser.parse_args()))
