"""Wrap one user-prepared vehicle directory for the existing .tlkuid picker."""

import argparse
from hashlib import sha256
import json
import os
from pathlib import Path
import struct
from tempfile import TemporaryDirectory
from zipfile import ZipFile, ZipInfo, ZIP_DEFLATED

from stage_inherited_candidate98 import walk_stage


MIB = 1024 * 1024
VEHICLE_SCHEMAS = {f"trainzlab-local-vehicle-preparation/{version}" for version in (2, 3, 4)}
CLASSIC_STEAM = "trainzlab-classic-steam-vehicle/1"
VEHICLE_SCHEMAS.add(CLASSIC_STEAM)
BUMP_TANGENTS = "bump_tangents.bin"


def describe_vehicle(root):
    manifest = root / "vehicle.json"
    if root.is_symlink() or manifest.is_symlink() or not 0 < manifest.stat().st_size <= MIB:
        raise ValueError("Expected a prepared traincar directory with a bounded vehicle.json")
    body = manifest.read_bytes()
    metadata = json.loads(body)
    user, content, version = metadata["kuid"]
    if (metadata["schema"] not in VEHICLE_SCHEMAS or root.name != f"{user}-{content}-{version}"
            or not -16777216 <= user <= 16777215 or not 0 <= content <= 0xffffffff or not 0 <= version <= 127):
        raise ValueError("Prepared traincar directory differs from its exact vehicle identity")
    owner = "vehicles/" + root.name
    files = {}
    members = {}
    folded = set()
    total = decoded = 0
    for directory, relative, _, names in walk_stage(root):
        for name in sorted(names):
            path = directory / name
            member = (relative / name).as_posix()
            logical = owner + "/" + member
            size = path.stat().st_size
            total += size
            if (len(files) >= 8192 or len(logical) > 450 or logical.casefold() in folded
                    or size > 64 * MIB or total > 256 * MIB):
                raise ValueError(f"Invalid or oversized prepared member {member}")
            data = body if path == manifest else path.read_bytes()
            digest = sha256(data).hexdigest()
            if size != len(data):
                raise ValueError(f"Prepared member extent changed: {member}")
            if member.startswith(("textures/", "cab-sidecar/textures/")):
                if (name != digest + ".png" or member not in ("textures/" + name, "cab-sidecar/textures/" + name)
                        or len(data) < 24 or data[:8] != b"\x89PNG\r\n\x1a\n" or data[12:16] != b"IHDR"):
                    raise ValueError(f"Prepared texture differs from its content-addressed PNG: {member}")
                width, height = struct.unpack_from(">II", data, 16)
                decoded += width * height * 4
                if not (1 <= width <= 4096 and 1 <= height <= 4096) or decoded > 128 * MIB:
                    raise ValueError("Prepared texture dimensions or decoded byte budget exceeded")
            elif (member not in {"vehicle.json", "meshes.bin", BUMP_TANGENTS, "donor.trc", "cab-sidecar/cab.json",
                                  "cab-sidecar/meshes.bin", "cab-sidecar/cab_catalogue.json",
                                  "cab-sidecar/cab_control_sources.json", "cab-sidecar/cab_materials.json",
                                  "cab-sidecar/bump_tangents.bin"}
                  and not member.startswith(("original/", "cab-sidecar/original/"))):
                raise ValueError(f"Unexpected prepared traincar member {member}")
            folded.add(logical.casefold())
            files[logical] = path
            members[logical] = {"size": size, "sha256": digest}
    required = {"vehicle.json", "meshes.bin", "original/body/config.chump"}
    if metadata["schema"] == CLASSIC_STEAM:
        placement = members.get(owner + "/original/placement.trc")
        if ("donor" in metadata or placement is None or placement["size"] > 8 * MIB or
                placement["sha256"] != metadata["sourcePlacement"]["bankSha256"]):
            raise ValueError("Classic steam preparation requires the exact retained native placement bank")
    if any(name.startswith(owner + "/cab-sidecar/") for name in files):
        required |= {"cab-sidecar/cab.json", "cab-sidecar/meshes.bin", "cab-sidecar/original/interior/config.chump"}
    if not {owner + "/" + name for name in required} <= files.keys():
        raise ValueError("Incomplete prepared traincar or cab sidecar")
    tangent = members.get(owner + "/" + BUMP_TANGENTS)
    if "bumpTangentsSha256" in metadata:
        if (tangent is None or tangent["size"] == 0 or tangent["size"] % 12 or
                tangent["sha256"] != metadata["bumpTangentsSha256"]):
            raise ValueError("Prepared traincar tangent bank differs from its manifest pin")
    elif tangent is not None:
        raise ValueError("Prepared traincar includes an unclaimed tangent bank")
    row = dict(user=user, content=content, version=version, name=metadata["name"], kind="traincar",
               folder=owner, converted=owner, dependencies=[])
    return dict(schema="trainzlab-prepared-kuid/1", assets=[row], members=members), files


def _write_member(output, name, data):
    entry = ZipInfo(name, date_time=(1980, 1, 1, 0, 0, 0))
    entry.create_system = 0
    output.writestr(entry, data, compress_type=ZIP_DEFLATED)


def write_package(destination, descriptor, files):
    if destination.suffix.casefold() != ".tlkuid" or destination.exists() or destination.is_symlink():
        raise ValueError("Choose a new .tlkuid destination")
    body = json.dumps(descriptor, ensure_ascii=True, separators=(",", ":")).encode("utf-8")
    if len(body) > 4 * MIB:
        raise ValueError("Prepared package manifest exceeds 4 MiB")
    with TemporaryDirectory(dir=destination.parent, prefix=".prepared-vehicle-") as scratch:
        archive = Path(scratch) / "vehicle.tlkuid"
        with ZipFile(archive, "w") as output:
            _write_member(output, "package.json", body)
            for name, path in files.items():
                data = path.read_bytes()
                expected = descriptor["members"][name]
                if len(data) != expected["size"] or sha256(data).hexdigest() != expected["sha256"]:
                    raise ValueError(f"Prepared traincar member changed during packaging: {name}")
                _write_member(output, name, data)
        if archive.stat().st_size > 256 * MIB:
            raise ValueError("Prepared archive exceeds 256 MiB")
        if os.name == "nt":
            archive.rename(destination)  # Windows rename refuses an existing destination.
        else:
            os.link(archive, destination)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("vehicle", type=Path)
    parser.add_argument("--output", type=Path, help="Write a new .tlkuid. Omit for a read-only preview.")
    args = parser.parse_args()
    descriptor, files = describe_vehicle(args.vehicle)
    if args.output is not None:
        write_package(args.output, descriptor, files)
    row, = descriptor["assets"]
    print(json.dumps(dict(kuid=f"{row['user']}:{row['content']}:{row['version']}", members=len(files),
                          unpackedBytes=sum(item["size"] for item in descriptor["members"].values()),
                          manifestSha256=descriptor["members"][row["folder"] + "/vehicle.json"]["sha256"])))
