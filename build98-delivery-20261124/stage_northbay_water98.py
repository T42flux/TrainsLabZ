"""Stage Northbay's verified water tower animation in a fresh private fixture."""

import argparse
import os
from pathlib import Path

from stage_highland_scene_preparation98 import digest, link, write
from stage_inherited_candidate98 import walk_stage


MAP = Path("maps/northbay-county-ts10")
MANIFEST = "6a4d85151c4a96aa029f3ea82aa3c04951b217faaac7b9e6317ee3c4457ecb24"
ANIMATION = "8acb327ae3ad6437d6ac1e6cd457b15c01610a1a55548697aa975ed42c139556"
MEMBER = MAP / "northbay-water-runtime/anim.kin"


def stage(base, animation, destination):
    if destination.exists() or destination.parent.resolve() != base.parent.parent.resolve():
        raise ValueError("Use a fresh sibling of the existing private stage")
    if (digest(base / MAP / "northbay-industry-source.json") != MANIFEST or
            (base / MEMBER).exists() or digest(animation) != ANIMATION):
        raise ValueError("Northbay's verified industry source or water tower animation differs")

    target_assets = destination / "TrainzResources"
    target_assets.mkdir(parents=True)
    for source, relative, _, files in walk_stage(base):
        parent = target_assets / relative
        parent.mkdir(exist_ok=True)
        for name in files:
            os.link(source / name, parent / name)
    link(animation, target_assets / MEMBER, ANIMATION)
    write(destination / "receipt.json", {
        "schema": "trainzlab-northbay-water-test/1", "assets": str(base),
        "industrySha256": MANIFEST, "members": {MEMBER.as_posix(): ANIMATION},
    })


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("base", type=Path)
    parser.add_argument("animation", type=Path)
    parser.add_argument("destination", type=Path)
    args = parser.parse_args()
    stage(args.base, args.animation, args.destination)
