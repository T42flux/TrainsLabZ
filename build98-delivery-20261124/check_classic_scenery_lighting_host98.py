"""Compare fresh portable scenery lighting against independently authored source and frozen host bytes."""
import argparse
from hashlib import sha256
import json
from pathlib import Path
import shutil
import struct
import subprocess
import sys

from PIL import Image

from import_local_kuid98 import package_sources, parse_jirf
from make_classic_scenery_inbox_fixture98 import zstring


def digest(data):
    return sha256(data).hexdigest()


def load(path):
    return json.loads(path.read_bytes())


def words(values):
    return [struct.pack("<f", value).hex() for value in values]


def check_parts(raw_source, prepared, owner, expected):
    source = next(raw_source.glob("**/panel.im"))
    terms = [row["material"] for row in parse_jirf(source.read_bytes())["meshes"]]
    converted = prepared / owner["converted"]
    result = load(converted / "asset.json")
    data = (converted / "meshes.bin").read_bytes()
    assert digest(data) == expected["hostMeshSha256"]
    assert result["name"] == expected["name"] and result["rotationRadians"] == expected["rotationRadians"]
    assert len(terms) == len(result["materials"]) == len(expected["meshes"])
    terms_by_name = {entry["name"]: entry for entry in terms}
    rows_by_name = {entry["name"]: entry for entry in result["materials"]}
    evidence = []
    for mesh in expected["meshes"]:
        name = mesh["material"]
        authored, row = terms_by_name[name], rows_by_name[name]
        base = words([*authored["diffuse"], authored["opacity"]])
        assert words(row["baseColor"]) == words(mesh["color"]) == base
        assert row["doubleSided"] is bool(authored["two_sided"])
        lighting = None
        if mesh["defaultLighting"]:
            assert "classicLighting" not in row
        else:
            lighting = {}
            for channel in ("ambient", "specular", "emissive", "shininess"):
                vector = channel != "shininess"
                actual = words(row["classicLighting"][channel] if vector else [row["classicLighting"][channel]])
                assert actual == words(mesh[channel] if vector else [mesh[channel]])
                assert actual == words(authored[channel] if vector else [authored[channel]])
                lighting[channel] = actual
        texture = prepared / "textures" / row["texture"].rsplit("/", 1)[-1]
        with Image.open(texture) as image:
            rgba = image.convert("RGBA")
            pixels = digest(rgba.tobytes())
            assert rgba.size == (mesh["width"], mesh["height"]) and pixels == mesh["rgbaSha256"]
        evidence.append(dict(name=name, baseColorWords=base, lightingWords=lighting, rgbaSha256=pixels))
    return evidence


def refusal_inputs(active, assets, output):
    source = next(active.glob("**/panel.im")).parent
    entries = [row["material"] for row in parse_jirf((source / "panel.im").read_bytes())["meshes"]]
    altered = [row for row in entries if row["textures"]][0]
    prefix = struct.pack("<I", 102) + zstring(altered["name"])
    name_and_terms = (prefix + struct.pack("<IIf13fI", 0, altered["two_sided"], altered["opacity"],
                      *altered["ambient"], *altered["diffuse"], *altered["specular"], *altered["emissive"],
                      altered["shininess"], 1))
    binding = struct.pack("<I", 1) + zstring("panel.texture") + struct.pack("<f", 1)
    expected = name_and_terms + binding
    replacements = {
        "read-only-role": name_and_terms + struct.pack("<I", 9) + binding[4:],
        "partial-diffuse": name_and_terms + binding[:-4] + struct.pack("<f", .5),
        "negative-power": name_and_terms[:-8] + struct.pack("<fI", -1, 1) + binding,
        "nonfinite-power": name_and_terms[:-8] + struct.pack("<fI", float("inf"), 1) + binding,
        "out-of-range-opacity": name_and_terms[:len(prefix) + 8] + struct.pack("<f", 1.25)
                                + name_and_terms[len(prefix) + 12:] + binding,
        "unknown-property": prefix + struct.pack("<I", 1) + zstring("property") + zstring("authored")
                            + name_and_terms[len(prefix) + 4:] + binding,
    }
    evidence = {}
    for case, replacement in replacements.items():
        target = output / case / source.name
        shutil.copytree(source, target)
        mesh = target / "panel.im"
        raw = bytearray(mesh.read_bytes())
        assert raw.count(expected) == 1
        offset = raw.index(expected)
        assert raw[offset - 8:offset - 4] == b"MATL" and raw[offset - 24:offset - 20] == b"CHNK"
        extent_change = len(replacement) - len(expected)
        for size in (4, offset - 20, offset - 4):
            struct.pack_into("<I", raw, size, struct.unpack_from("<I", raw, size)[0] + extent_change)
        raw[offset:offset + len(expected)] = replacement
        mesh.write_bytes(raw)
        upstream = digest(mesh.read_bytes())
        result = output / (case + ".tlkuid")
        row, = package_sources([target], assets, result)
        assert row["status"] != "prepared" and not result.exists(), row
        assert "Unsupported authored rigid scenery lighting contract" in str(row), row
        assert upstream == digest(mesh.read_bytes())
        evidence[case] = dict(sourceSha256=upstream, result=row)
    return evidence


def check_public_cdp2(fixture, assets, prepared, output, loose):
    target = output / "host-cdp2-prepared"
    archive = fixture / "scenery.cdp2"
    imported = subprocess.run([sys.executable, "-B", str(Path(__file__).with_name("import_local_kuid98.py")),
                               "--assets", str(assets), "--package-folder", str(target), str(archive)],
                              check=True, capture_output=True)
    rows = json.loads(imported.stdout)["assets"]
    archived = load(target / "package.json")
    assert len(rows) == 2 and all(row["status"] == "prepared" for row in rows), rows
    assert loose["assets"] == archived["assets"]
    assert {name: record for name, record in loose["members"].items() if name.startswith("textures/")} == {
        name: record for name, record in archived["members"].items() if name.startswith("textures/")}
    archive_identities = []
    for owner in archived["assets"]:
        relative = Path(owner["converted"])
        description = load(target / relative / "asset.json")
        identity = description.pop("downloadStationId")
        assert identity == f"{owner['user']}:{owner['content']}"
        archive_identities.append(identity)
        assert description == load(prepared / relative / "asset.json")
        assert (target / relative / "meshes.bin").read_bytes() == (prepared / relative / "meshes.bin").read_bytes()
    originals = {name: record["sha256"] for name, record in archived["members"].items() if name.startswith("hash-")}
    expected = load(fixture / "fixture.json")
    assert originals == expected["rawMembers"]["scenery-cdp2-owners"]
    assert digest(archive.read_bytes()) == expected["archives"][archive.name]
    return dict(archiveSha256=digest(archive.read_bytes()), rows=rows, owners=len(archived["assets"]),
                retainedOriginals=len(originals), matchingMaterialValues=True, matchingMeshesAndTextures=True,
                downloadStationIds=archive_identities)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("fixture", type=Path)
    parser.add_argument("assets", type=Path)
    parser.add_argument("output", type=Path)
    options = parser.parse_args()
    fixture, assets, output = (path.resolve() for path in (options.fixture, options.assets, options.output))
    control = fixture / "prepared-folder"
    expected = load(fixture / "fixture.json")
    sources = [fixture / prefix for prefix in ("default-loose", "lighting-loose")]
    output.mkdir()
    prepared = output / "host-prepared"
    rows = package_sources(sources, assets, prepared, directory=True)
    assert len(rows) == 2 and all(row["status"] == "prepared" for row in rows), rows
    manifests = [load(path / "package.json") for path in (control, prepared)]
    old, new = manifests
    assert old["assets"] == new["assets"] and old["members"].keys() == new["members"].keys()
    active = new["assets"][1]["converted"] + "/asset.json"
    assert all((control / name).read_bytes() == (prepared / name).read_bytes()
               for name in new["members"] if name != active)
    assert old["members"][active] != new["members"][active]
    for name, record in new["members"].items():
        raw = (prepared / name).read_bytes()
        assert record == dict(size=len(raw), sha256=digest(raw))
    parts = [check_parts(source, prepared, owner, oracle)
             for source, owner, oracle in zip(sources, new["assets"], expected["assets"], strict=True)]
    original_hashes = {directory.name: {path.relative_to(directory).as_posix(): digest(path.read_bytes())
                                       for path in sorted(directory.rglob("*")) if path.is_file()}
                       for directory in sources}
    assert all(hashes == expected["rawMembers"][source] for source, hashes in original_hashes.items())
    refusals = refusal_inputs(sources[1], assets, output)
    cdp2 = check_public_cdp2(fixture, assets, prepared, output, new)
    evidence = dict(fixtureSha256=digest((fixture / "fixture.json").read_bytes()),
                    hostImporterSha256=digest(Path(__file__).with_name("import_local_kuid98.py").read_bytes()),
                    identicalMembers=len(new["members"]) - 1, changedMember=active,
                    packageSha256=digest((prepared / "package.json").read_bytes()),
                    parts=parts, refuses=refusals, preparation=rows, publicCdp2=cdp2)
    (output / "result.json").write_text(json.dumps(evidence, indent=2) + "\n", encoding="utf-8")
    print(f"PASS {sum(map(len, parts))} parts, {evidence['identicalMembers']} byte-identical members, {len(refusals)} refusals")


if __name__ == "__main__":
    main()
