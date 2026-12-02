"""Build repeatable synthetic Track Objects and verify host conversion and refusals."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
import struct
from zipfile import ZipFile

from import_local_kuid98 import add_sources, data_root, label, package_sources, source_folder
from make_local_kuid_fixture98 import USER, im, png


def chunk(name, kind, data):
    field = name.encode() + b"\0"
    return struct.pack("<I", len(field) + 2 + len(data)) + bytes([len(field)]) + field + bytes([kind]) + data


def chump(key, offset_bits):
    user, content, revision = key
    body = chunk("kuid", 13, struct.pack("<II", user | revision << 25, content))
    for field, value in (("kind", "scenery"), ("username", "Synthetic right rail post"),
                         ("category-class", "TO"), ("asset-filename", "post")):
        body += chunk(field, 3, value.encode() + b"\0")
    body += chunk("trackside", 2, struct.pack("<I", offset_bits))
    return b"ACS$" + struct.pack("<III", 1, 0, len(body)) + body


def write_asset(root, content, extra="", *, kind="scenery", mesh="onetex", offset_bits=None):
    key = USER, content, 2
    folder = root / source_folder(key)
    folder.mkdir(parents=True)
    if offset_bits is not None:
        name = "config.chump"
        raw = chump(key, offset_bits)
    else:
        name = "config.txt"
        raw = (f"kuid <kuid2:{label(key)}>\nkind {kind}\nusername \"Synthetic rail post {content}\"\n"
               f"category-class TO\ntrackside -1.625\nasset-filename post\n{extra}").encode()
    (folder / name).write_bytes(raw)
    (folder / "post.texture.txt").write_bytes(b"Primary=post.png\n")
    png(folder / "post.png", 32, 32, ((227, 145, 16), (140, 68, 21)))
    im(folder / "post.im", "post.texture", (.2, .2, 1.8), material_type=mesh)
    return key, name, raw


def check(output):
    output.mkdir()
    assets = output / "assets"
    assets.mkdir()
    (assets / "manifest.json").write_bytes(b"{}")
    loose = output / "loose"
    # Next binary32 after 2.125. The rounded config display loses this bit.
    expected_words = (0xBFD00000, 0x40080001)
    accepted = (write_asset(loose, 193011), write_asset(loose, 193012, offset_bits=expected_words[1]))
    for content, fields, options in (
        (193013, 'script "control"\nclass "Control"\n', {}),
        (193014, 'name "Label"\nfontsize .2\n', {}),
        (193015, "", {"kind": "mosignal"}),
        (193016, "", {"kind": "mospeedboard"}),
        (193017, "", {"mesh": "reflect"}),
        (193018, "mesh-table invalid\n", {}),
    ):
        write_asset(loose, content, fields, **options)
    direct = output / "direct"
    archive_path, folder = output / "passive.tlkuid", output / "prepared"
    install = add_sources([loose], direct, assets)
    prepared = package_sources([loose], assets, archive_path)
    folder_rows = package_sources([loose], assets, folder, directory=True)
    refusals = {row["kuid"]: row["reason"] for row in install if row["status"] in ("unsupported", "conversion-failed")}
    assert len(refusals) == 6, install
    assert [row["status"] for row in install].count("installed") == 2, install
    for rows in (prepared, folder_rows):
        assert [row["status"] for row in rows].count("prepared") == 2, rows
        assert all(row["kuid"] in refusals for row in rows if row["status"] != "prepared"), rows

    with ZipFile(archive_path) as archive:
        descriptor = json.loads(archive.read("package.json"))
        assert (folder / "package.json").read_bytes() == archive.read("package.json")
        readback = []
        for preserved, binary32, declared in zip(accepted, expected_words, descriptor["assets"], strict=True):
            key, name, raw = preserved
            assert declared["kind"] == "trackside" and declared["content"] == key[1], declared
            config = declared["folder"] + "/" + name
            converted = declared["converted"] + "/asset.json"
            assert archive.read(config) == raw == (data_root(direct) / "local" / config).read_bytes()
            row = json.loads(archive.read(converted))
            offset_word, = struct.unpack("<I", struct.pack("<f", row["trackside"]["offset"]))
            assert offset_word == binary32 and row["trackside"]["meshFiles"] == ["post.im"], row
            readback.append({"kuid": label(key), "offsetBits": f"{offset_word:08x}",
                             "configSha256": sha256(raw).hexdigest()})
        assert all((folder / name).read_bytes() == archive.read(name) for name in descriptor["members"])
    return {"packageSha256": sha256(archive_path.read_bytes()).hexdigest(), "accepted": readback, "refusals": refusals}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    receipt = json.dumps(check(args.output), indent=2) + "\n"
    (args.output / "host-result.json").write_text(receipt, encoding="utf-8")
    print(receipt, end="")
