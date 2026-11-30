"""Extract the C-41's original ground-attachment frames from its three authorized CDPs."""

import argparse
import json
from pathlib import Path
from tempfile import TemporaryDirectory

from import_local_kuid98 import parse_jirf
from prepare_highland_c41_geometry98 import original
from prepare_powered_vehicle98 import digest, frames


ENTRY = "81b2b5709a0bf41a7a53248239239761f9201ee5d8f6bde16dc18b93751dfc4e"
GEOMETRY = "05d62810c5193a92088823c6b012ca196465f3a4c320af6665f4ba03ee67efc5"


def prepare(source, cache, output):
    blobs = [(source / "highland-steaming-chips-entry-bank-r1.json").read_bytes(),
             (source / "highland-c41-geometry-private-r1/geometry.json").read_bytes()]
    if tuple(map(digest, blobs)) != (ENTRY, GEOMETRY):
        raise ValueError("The original C-41 geometry or Steaming Chips package index differs.")
    entry, geometry = map(json.loads, blobs)
    pins = entry["identifiedLocalPackages"]
    result = {}
    with TemporaryDirectory(prefix=".c41-bogie-ground-", dir=output.parent) as temporary:
        for row in geometry["bogies"]:
            asset = original(cache, pins, row["kuid"], Path(temporary) / row["role"])
            mesh = asset.read(row["source"])
            if digest(mesh) != row["sha256"]:
                raise ValueError("The C-41 attachment source differs from the rendered bogie.")
            mounts = frames(parse_jirf(mesh))
            ground = {name: value for name, value in mounts.items() if name.startswith("a.ground")}
            expected = [f"a.ground{i}" for i in range(len(ground))]
            if set(ground) != set(expected):
                raise ValueError("Non-contiguous original C-41 ground-attachment names.")
            result[str(row["slot"])] = dict(kuid=row["kuid"], geometrySha256=row["sha256"],
                                           frames={name: ground[name] for name in expected})
    receipt = dict(schema="trainzlab-highland-c41-bogie-ground/1", geometrySha256=GEOMETRY, slots=result)
    with output.open("xb") as stream:
        stream.write((json.dumps(receipt, indent=2) + "\n").encode("utf-8"))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("source", "cache", "output"):
        parser.add_argument(name, type=Path)
    args = parser.parse_args()
    prepare(args.source, args.cache, args.output)
