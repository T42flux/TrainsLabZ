"""Authenticate and stage the original open-baseboard edge textures."""

import argparse
from hashlib import sha256
from pathlib import Path
import sys


HERE = Path(__file__).resolve().parent
SOURCE = HERE / "baseboard-edge-textures98"
DIRECTORY = Path("local/terrain")
TEXTURES = {
    "rubbermesh.tga": "21dc351e4fbf944671e034eda6001459c194246721498b4c870471fff1357ff7",
    "rubbertop.tga": "cc4613f495503378a3aee3e4f90c6ba93acc6ad0c7fcfe64ed357e79c157726b",
}


def authenticate(name, data):
    digest = sha256(data).hexdigest()
    if len(data) != 12332 or digest != TEXTURES[name]:
        raise ValueError(f"Original baseboard texture differs: {name} ({digest})")
    return data


def reproduce(archive_path):
    sys.path.insert(0, str(HERE.parent / "TrainsLabZ/tools/content"))
    from ja_format import JaArchive

    archive = JaArchive(archive_path)
    try:
        result = {}
        for name in TEXTURES:
            member = "Surveyor/" + name
            _, entry = archive.find(member)
            data, complete, _ = archive.get_data(entry)
            if not complete or not archive.check(entry, data):
                raise ValueError(f"Incomplete or CRC-invalid original member: {member}")
            result[name] = authenticate(name, data)
        for stem in ("RubberMesh", "RubberTop"):
            member = "Surveyor/" + stem + ".texture.txt"
            _, entry = archive.find(member)
            data, complete, _ = archive.get_data(entry)
            lines = data.decode("ascii").lower().splitlines()
            if not complete or not archive.check(entry, data) or lines != [f"primary={stem.lower()}.tga", "tile=st"]:
                raise ValueError(f"Original baseboard texture flags differ: {member}")
        return result
    finally:
        archive.close()


def write_textures(directory, members):
    directory.mkdir(parents=True, exist_ok=True)
    for name, data in members.items():
        target = directory / name
        if target.is_file():
            authenticate(name, target.read_bytes())
        else:
            with target.open("xb") as file:
                file.write(data)


def install(assets):
    members = {name: authenticate(name, (SOURCE / name).read_bytes()) for name in TEXTURES}
    write_textures(assets / DIRECTORY, members)
    return [{"path": (DIRECTORY / name).as_posix(), "bytes": len(data), "sha256": TEXTURES[name]}
            for name, data in members.items()]


def android_members(payload):
    resources = payload / "TrainzResources"
    assets = resources if (resources / "manifest.json").is_file() else payload / "assets"
    entries = []
    for name in TEXTURES:
        path = assets / DIRECTORY / name
        authenticate(name, path.read_bytes())
        destination = Path("assets") / DIRECTORY / name
        entries.append(dict(file=str(path), destination=destination.as_posix(), sha256=TEXTURES[name]))
    return entries


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    group = parser.add_mutually_exclusive_group(required=True)
    group.add_argument("--extract-original", type=Path)
    group.add_argument("--install-assets", type=Path)
    args = parser.parse_args()
    if args.extract_original is not None:
        write_textures(SOURCE, reproduce(args.extract_original))
    else:
        for row in install(args.install_assets):
            print(row)
