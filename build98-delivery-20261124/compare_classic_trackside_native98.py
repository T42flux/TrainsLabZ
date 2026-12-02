"""Compare native Track Object output to independently authored source and the offline converter."""

import argparse
import hashlib
import json
import struct
from pathlib import Path

from PIL import Image


def sha(raw):
    return hashlib.sha256(raw).hexdigest()


def words(values):
    return [struct.pack("<f", value).hex() for value in values]


def png(root, runtime_ref):
    assert runtime_ref.startswith("addons/textures/"), runtime_ref
    raw = root / runtime_ref.removeprefix("addons/")
    with Image.open(raw) as image:
        rgba = image.convert("RGBA")
        return [rgba.size, sha(rgba.tobytes()), sha(raw.read_bytes())]


def compare(local, prepared, oracle, legacy):
    receipts = {}
    local_source = {f.relative_to(local).as_posix(): sha(f.read_bytes())
                    for f in local.glob("hash-*/*/**/*") if f.is_file()}
    expected_source = {f.relative_to(prepared).as_posix(): sha(f.read_bytes())
                       for f in prepared.glob("hash-*/*/**/*") if f.is_file()}
    if legacy:
        config = next((prepared.parent / "legacy-metadata").glob("**/*197173*/config.chump"))
        destination = next(name for name in expected_source if "197173 " in name and name.endswith("/config.chump"))
        expected_source[destination] = sha(config.read_bytes())
    assert local_source == expected_source, (local_source, expected_source)
    for key, expected in oracle.items():
        folder = Path("converted") / key.replace(":", "-")
        actual = json.loads((local / folder / "asset.json").read_bytes())
        old = json.loads((prepared / folder / "asset.json").read_bytes())
        assert actual["kind"] == expected["kind"] and actual["name"] == expected["name"], actual
        original, native = expected["trackside"], actual["trackside"]
        assert words([native["offset"]]) == words([original["offset"]]), (native, original)
        assert native["meshFiles"] == original["meshFiles"], (native, original)
        assert "speedMps" in native if "speedMps" in original else "speedMps" not in native
        if "speedMps" in original:
            assert words([native["speedMps"]]) == words([original["speedMps"]]), (native, original)
        mesh_hash = sha((local / folder / "meshes.bin").read_bytes())
        assert mesh_hash == expected["meshSha256"], (key, mesh_hash, expected["meshSha256"])
        assert len(actual["materials"]) == len(old["materials"])
        images = {}
        for index, (a, b) in enumerate(zip(actual["materials"], old["materials"])):
            assert a["baseColor"] == b["baseColor"] and a["doubleSided"] == b["doubleSided"], (a, b)
            native_png, old_png = png(local, a["texture"]), png(prepared, b["texture"])
            assert native_png[:2] == old_png[:2], (native_png, old_png)
            images[f"body-{index}"] = {"size": native_png[0], "rgbaSha256": native_png[1],
                                       "pngBytesEqual": native_png[2] == old_png[2]}
        if "signal" in original:
            a, b = original["signal"], native["signal"]
            assert a["aspects"] == b["aspects"] and list(a["options"]) == list(b["options"]), (a, b)
            for field in a["options"]:
                assert words([a["options"][field]]) == words([b["options"][field]])
            assert len(a["lights"]) == len(b["lights"])
            for old_lamp, new_lamp in zip(a["lights"], b["lights"]):
                index = old_lamp["index"]
                assert new_lamp["index"] == index, (old_lamp, new_lamp)
                assert words(old_lamp["position"]) == words(new_lamp["position"]), (old_lamp, new_lamp)
                assert words(old_lamp["orientation"]) == words(new_lamp["orientation"]), (old_lamp, new_lamp)
                native_png, old_png = png(local, new_lamp["texture"]), png(prepared, old_lamp["texture"])
                assert native_png[:2] == old_png[:2], (native_png, old_png)
                images[f"lamp-{index}"] = {"size": native_png[0], "rgbaSha256": native_png[1],
                                           "pngBytesEqual": native_png[2] == old_png[2]}
        receipts[key] = {"meshSha256": mesh_hash, "offsetWord": words([native["offset"]])[0],
                         "trackside": native, "images": images}
    return {"originalMembersSha256": actual_original_members(local_source), "assets": receipts}


def actual_original_members(items):
    return {name: items[name] for name in sorted(items)}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("fixture", type=Path)
    parser.add_argument("receipts", type=Path)
    args = parser.parse_args()
    oracle = json.loads((args.fixture / "oracle.json").read_bytes())
    results = {}
    for name in ("native-cdp", "native-folder", "legacy-metadata-folder", "prepared-control"):
        local = args.receipts / name / "UserData" / "local"
        results[name] = compare(local, args.fixture / "prepared", oracle, name == "legacy-metadata-folder")
    (args.receipts / "decoded-equivalence.json").write_text(json.dumps(results, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
