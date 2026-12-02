"""Author native passive, speedboard and signal inputs and capture their offline metadata oracle."""

import argparse
import json
from pathlib import Path
import shutil
import struct

from check_classic_source_ground_textures98 import USER, REVISION, archive, envelope, field, native_key, native_text, pixels
from import_local_kuid98 import package_sources, source_folder
from make_classic_scenery_inbox_fixture98 import chunk, part, sha, zstring


PASSIVE, SPEED, SIGNAL = 197171, 197172, 197173
LIGHTS = {
    9: ((-.375, .8125, 2.125), (0, 1, 0, -1, 0, 0, 0, 0, 1)),
    2: ((.265625, -.15625, 1.4375), (1, 0, 0, 0, 0, 1, 0, -1, 0)),
}
ASPECTS = {0: [9, 2], 4: [2], 8: [9]}
OFFSET = {PASSIVE: 0xBF880001, SPEED: 0x3ED00001, SIGNAL: 0x3FB00003}
SPEED_WORD, OVERLAP = 0x40F00003, 0x41AA0001


def number(name, word, kind=2):
    return field(name, kind, struct.pack("<I", word))


def signal_metadata(invalid):
    lights = b"".join(field(str(index), 0, native_text("corona", f"coronas/c{index}.png") +
                      (number("flash", 1, 1) if invalid and index == 9 else b"")) for index in LIGHTS)
    masks = b"".join(field(str(state), 0, field("light", 1 if state == 4 else 2,
                    struct.pack(f"<{len(mask)}{'i' if state == 4 else 'f'}", *mask)))
                    for state, mask in ASPECTS.items())
    return field("lights", 0, lights) + field("signals", 0, masks) + number("overlap", OVERLAP) +         number("double-blocking", 1, 1) + number("overlap-track-circuited", 1, 1)


def owner(root, content, kind, *, invalid=False, text=False):
    path = root / source_folder((USER, content, REVISION))
    model = path / "parts"
    model.mkdir(parents=True)
    metadata = {
        PASSIVE: b"",
        SPEED: number("speedlimit", SPEED_WORD),
        SIGNAL: signal_metadata(invalid),
    }[content]
    name = {PASSIVE: "Test Rail Survey Post", SPEED: "Test Yard Limit Board", SIGNAL: "Test Offset Two-lamp Signal"}[content]
    fields = (native_key("kuid", content) + native_text("kind", kind) + native_text("username", name) +
              native_text("username-fr", "Repère indépendant") + native_text("category-region", "AU") +
              native_text("asset-filename", "parts/railfixture") + number("trackside", OFFSET[content]) + metadata)
    if text:
        assert content == PASSIVE
        offset, = struct.unpack("<f", struct.pack("<I", OFFSET[content]))
        (path / "config.txt").write_text(f'kuid <kuid2:{USER}:{content}:{REVISION}>\nkind "{kind}"\n'
                                         f'username "{name}"\ncategory-region "AU"\ntrackside {offset!r}\n'
                                         'asset-filename "parts/railfixture"\n', encoding="utf-8")
    else:
        (path / "config.chump").write_bytes(envelope(fields))
    vertices = [(-.3125, -.0625, .03125, 0, 1), (.671875, -.03125, .125, 1, 1),
                (.1875, -.078125, 2.5, .4, 0), (.21875, .59375, .46875, .8, .7)]
    model_data = part(0, "authored asymmetric rail fixture", "body.texture", (.75, .875, 1), vertices,
                      [0, 1, 2, 0, 2, 3], (0, -1, 0), 1)
    (model / "body.texture.txt").write_text("Primary=body.png\n", encoding="ascii")
    pixels(model / "body.png", (17, 13), rgba=False, seed=content % 255)
    if content == SIGNAL:
        coronas = path / "coronas"
        coronas.mkdir()
        attachments = struct.pack("<II", 100, len(LIGHTS))
        for index, (position, orientation) in LIGHTS.items():
            attachments += zstring(f"a.light{index}") + struct.pack("<12f", *orientation, *position)
            pixels(coronas / f"c{index}.png", (11 + index, 13), rgba=True, seed=index * 10)
        model_data += chunk(b"ATCH", attachments)
    (model / "railfixture.im").write_bytes(chunk(b"JIRF", b"IDXM" + model_data))
    return path


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    root = args.output.resolve()
    root.mkdir()
    kinds = ((PASSIVE, "scenery"), (SPEED, "mospeedboard"), (SIGNAL, "mosignal"))
    for content, kind in kinds:
        owner(root / "binary", content, kind)
    owner(root / "text", PASSIVE, "scenery", text=True)
    shutil.copytree(root / "binary", root / "invalid")
    broken = root / "invalid" / source_folder((USER, SIGNAL, REVISION)) / "config.chump"
    raw = broken.read_bytes()
    old_signal = signal_metadata(False)
    assert raw[16:].count(old_signal) == 1
    broken.write_bytes(envelope(raw[16:].replace(old_signal, signal_metadata(True))))
    (root / "trackside.cdp2").write_bytes(archive(root / "binary", 2))
    (root / "invalid.cdp2").write_bytes(archive(root / "invalid", 2))
    assets = root / "offline-assets"
    assets.mkdir()
    (assets / "manifest.json").write_bytes(b"{}")
    prepared = root / "prepared"
    rows = package_sources([root / "binary"], assets, prepared, directory=True)
    assert len(rows) == 3 and all(row["status"] == "prepared" for row in rows), rows
    oracle = {}
    for content, kind in kinds:
        key = f"{USER}:{content}:{REVISION}"
        folder = prepared / "converted" / key.replace(":", "-")
        info = json.loads((folder / "asset.json").read_bytes())
        oracle[key] = dict(sourceKind=kind, name=info["name"], kind=info["kind"], trackside=info["trackside"],
                           meshSha256=sha((folder / "meshes.bin").read_bytes()))
    (root / "oracle.json").write_text(json.dumps(oracle, indent=2) + "\n", encoding="utf-8")

    # These display/catalogue fields are common on legacy owners. The earlier
    # offline standalone importer is the geometry oracle, so keep this copy separate.
    legacy = root / "legacy-metadata"
    shutil.copytree(root / "binary", legacy)
    config = legacy / source_folder((USER, SIGNAL, REVISION)) / "config.chump"
    data = config.read_bytes()[16:]
    old_name = native_text("username", "Test Offset Two-lamp Signal")
    assert data.count(old_name) == 1
    data = data.replace(old_name, native_text("name", "Test Offset Two-lamp Signal"))
    extra = (native_text("region", "Australia") + native_text("type", "Trackside fixtures") +
             native_text("description-es", "Señal de prueba") + native_text("category-region-0", "AU") +
             native_text("category-era-0", "1990s") + native_text("dsid", "fixture-dsid") +
             native_text("function", "TrackSignal") + number("light", 1, 1))
    config.write_bytes(envelope(data + extra))


if __name__ == "__main__":
    main()
