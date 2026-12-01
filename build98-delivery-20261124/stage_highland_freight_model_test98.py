"""Stage a private resource-only fixture for the Highland freight admission check."""

import argparse
import os
from pathlib import Path

from stage_highland_scene_preparation98 import digest, link, read, write
from stage_inherited_candidate98 import walk_stage


PROFILE = Path("maps/highland-valley-industries-trs22/sessions/steaming-chips")
EXTENSION = "079628b5fdee3d7e1d35c35fda9fc8759ad5b9c840e87d72174ce977fdabcdc7"
PIXELS = {
    "woodchips.rgba": "9447eeae06f0a142755d47383a26eeb8fabe82d73a4797439797bba309c6b40a",
    "coal.rgba": "36d9a4bb63d8f6e99ab4923d3ed1c7f69f9e16ebc3d7b6935a1b743044e5ebbc",
}


def stage(base, extension, pixels, destination):
    if destination.exists() or destination.parent.resolve() != base.parent.parent.resolve():
        raise ValueError("Use a fresh sibling of the existing private stage")
    profile = base / PROFILE
    receipt = read(extension / "receipt.json")
    if (digest(extension / "receipt.json") != EXTENSION or
            receipt["schema"] != "trainzlab-highland-roster-extension/1" or receipt["profileKuid"] != "852338:100185:0" or
            digest(profile / "entry.json") != receipt["entrySha256"] or
            digest(profile / "roster/46162_50005_12/geometry.json") != receipt["inheritedPrrSha256"]):
        raise ValueError("The installed Highland session and truck inputs do not match the authorized extension")

    plan = {}
    for name, expected in receipt["members"].items():
        member = Path(name)
        if member.is_absolute() or ".." in member.parts or member.anchor:
            raise ValueError(f"Unexpected freight model path: {name}")
        plan[Path("roster-extension") / member] = (extension / member, expected)
    plan[Path("roster-extension/receipt.json")] = (extension / "receipt.json", EXTENSION)
    for name, expected in PIXELS.items():
        plan[Path("freight-product-textures") / name] = (pixels / name, expected)
    for member, (source, expected) in plan.items():
        if (profile / member).exists() or digest(source) != expected:
            raise ValueError(f"Unexpected freight fixture input: {member}")

    target_assets = destination / "TrainzResources"
    target_assets.mkdir(parents=True)
    for source, relative, _, files in walk_stage(base):
        parent = target_assets / relative
        parent.mkdir(exist_ok=True)
        for name in files:
            os.link(source / name, parent / name)
    for member, (source, expected) in plan.items():
        link(source, target_assets / PROFILE / member, expected)
    write(destination / "receipt.json", {
        "schema": "trainzlab-highland-freight-model-test/1", "privateLocalFixture": True,
        "inheritedAssets": str(base), "profileKuid": receipt["profileKuid"], "extensionSha256": EXTENSION,
        "members": {member.as_posix(): expected for member, (_, expected) in plan.items()},
    })


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("base", "extension", "pixels", "destination"):
        parser.add_argument(name, type=Path)
    args = parser.parse_args()
    stage(args.base, args.extension, args.pixels, args.destination)
