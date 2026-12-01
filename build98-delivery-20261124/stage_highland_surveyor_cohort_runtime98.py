"""Stage the verified Highland review cohort beside the existing private route fixture."""

import argparse
import os
from pathlib import Path

from stage_highland_scene_preparation98 import digest, link, read, write
from stage_inherited_candidate98 import walk_stage


REVIEW = "surveyor-content.review.json"
REVIEW_SHA = "c2937729ec56b399330357ba8980a88f1cd0f8e69970102a1c3df3b6dbe4ad58"
MAP = Path("maps/highland-valley-industries-trs22")


def stage(base, review, destination):
    if destination.exists() or destination.parent.resolve() != base.parent.parent.resolve():
        raise ValueError("Use a fresh sibling of the existing private stage")
    descriptor = review / REVIEW
    if digest(descriptor) != REVIEW_SHA or (base / MAP / "surveyor-content.json").exists():
        raise ValueError("The Highland private staging inputs differ from the reviewed cohort")

    declarations = read(descriptor)["files"]
    plan = {}
    for item in declarations:
        relative = Path(item["path"])
        if (relative.anchor or ".." in relative.parts or not relative.is_relative_to(MAP) or
                relative in plan or digest(review / relative) != item["sha256"]):
            raise ValueError(f"Invalid reviewed Highland member: {relative}")
        plan[relative] = item["sha256"]
    if len(plan) != 82:
        raise ValueError("The complete Highland cohort must have 82 source pins")

    target = destination / "TrainzResources"
    target.mkdir(parents=True)
    for source, relative, _, files in walk_stage(base):
        parent = target / relative
        parent.mkdir(exist_ok=True)
        for name in files:
            if relative / name not in plan:
                os.link(source / name, parent / name)
    for relative, expected in plan.items():
        link(review / relative, target / relative, expected)
    link(descriptor, target / REVIEW, REVIEW_SHA)
    write(destination / "receipt.json", {
        "schema": "trainzlab-highland-editor-runtime-fixture/1", "inheritedAssets": str(base),
        "reviewSha256": REVIEW_SHA, "memberCount": len(plan),
    })


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("base", type=Path)
    parser.add_argument("review", type=Path)
    parser.add_argument("destination", type=Path)
    args = parser.parse_args()
    stage(args.base, args.review, args.destination)
