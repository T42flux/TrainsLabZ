"""Build mixed Classic sources from the independent consist and ground fixture banks."""

import argparse
import hashlib
import json
from pathlib import Path
from shutil import copytree
import struct

from PIL import Image
from check_classic_source_ground_textures98 import coded_member, field, native_text
from import_local_kuid98 import folder_key, label, package_sources


def native_key(name, key):
    user, content, revision = key
    return field(name, 13, struct.pack("<II", (user & 0x1ffffff) | (revision << 25), content))


def key_table(name, keys):
    return field(name, 0, b"".join(native_key(str(index), key) for index, key in enumerate(keys)))


def write_cdp(source, target, version, mode, *, license_text="Project-authored interoperability fixture",
              false_contents=False, foreign_requirement=False):
    def files(folder):
        children = []
        for member in sorted(folder.iterdir()):
            if member.is_dir():
                children.append(field(member.name, 0, files(member)))
            elif member.name != "config.chump":
                raw = member.read_bytes()
                children.append(field(member.name, 4, struct.pack("<I", len(raw)) + coded_member(raw, mode)))
        return b"".join(children)

    keys, owners = [], []
    for config in sorted(source.rglob("config.chump")):
        key = folder_key(config.parent.name)
        keys.append(key)
        member_bytes = files(config.parent)
        body = config.read_bytes()[16:] + field("compression", 3, b"LZSS\0\0" if version == 0 else b"LZSS\0")
        if member_bytes:
            body += native_text("dsid", f"{key[0]}:{key[1]}")
        owners.append(field(f"<kuid2:{label(key)}>", 0, body + field("files", 0, member_bytes)))

    provider_keys = [(8123456, 403171, 2), (8123456, 403174, 2), (8123456, 194105, 0)]
    metadata = (native_text("kind", "archive") + native_text("username", "Classic mixed fixture") +
                native_text("license", license_text) + field("package-version", 1, struct.pack("<I", 1)) +
                field("thumbnail", 4, b"Original author preview metadata") + field("obsolete-table", 0, b"") +
                key_table("contents-table", keys[:-1] if false_contents else keys) +
                key_table("kuid-table", provider_keys + ([(8123456, 194199, 2)] if foreign_requirement else [])))
    body = metadata + field("assets", 0, b"".join(owners))
    target.write_bytes(struct.pack("<4sIII", b"ACS$", version, 0, len(body)) + body)


def create(root, stock, grounds, consists):
    root.mkdir()
    loose = root / "hash-root"
    for bank in (grounds / "archive-owners", consists / "loose"):
        copytree(bank, loose, dirs_exist_ok=True)
    write_cdp(loose, root / "mixed.cdp2", 1, 2)
    write_cdp(loose, root / "mixed-v0.cdp", 0, None)
    write_cdp(loose, root / "wrong-contents.cdp2", 1, None, false_contents=True)
    write_cdp(loose, root / "undeclared-requirement.cdp2", 1, None, foreign_requirement=True)
    write_cdp(loose, root / "restricted.cdp2", 1, None, license_text="Requires purchase")

    for label, source in (("folder", loose), ("cdp", root / "mixed.cdp2"), ("cdp-v0", root / "mixed-v0.cdp")):
        output = root / "oracle" / label
        output.parent.mkdir(exist_ok=True)
        rows = package_sources([source], stock, output, directory=True, dependency_state=consists / "reference-state")
        assert len(rows) == 4 and all(row["status"] == "prepared" for row in rows), rows
        manifest = json.loads((output / "package.json").read_bytes())
        rgba = {}
        for row in manifest["assets"]:
            if row["kind"] == "groundtexture":
                details = json.loads((output / row["converted"] / "asset.json").read_bytes())
                texture = details["materials"][0]["texture"].removeprefix("addons/")
                with Image.open(output / texture) as image:
                    rgba[row["converted"]] = hashlib.sha256(image.convert("RGBA").tobytes()).hexdigest()
        (output / "oracle-rgba.json").write_text(json.dumps(rgba, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    parser.add_argument("stock", type=Path)
    parser.add_argument("grounds", type=Path)
    parser.add_argument("consists", type=Path)
    args = parser.parse_args()
    create(*(path.resolve() for path in (args.output, args.stock, args.grounds, args.consists)))
