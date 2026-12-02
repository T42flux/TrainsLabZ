"""Prepare and verify the exact older Highland GS-4 tender body without installing a traincar."""

import argparse
import io
from pathlib import Path, PurePosixPath
import struct
import subprocess
from tempfile import TemporaryDirectory

from PIL import Image

from import_local_kuid98 import config_key, flatten_mesh, parse_jirf, scalar, scan_cdp, write_json
from prepare_garratt_vehicle98 import GarrattConversion
from prepare_powered_vehicle98 import PreparedSource, digest


KEY = (591356, 100075, 0)
ARCHIVE_NAME = "e8yl5f811267.cdp"
ARCHIVE_SHA = "630d9a2cc96bf48523b76926fd6f236e66009346b9e28eb44ff5975b772a9ade"
CONFIG_SHA = "6dd378294839fa03003feb771ed3aac34872db45acc1601bbf970baa38042bbf"
BODY_SHA = "486b1e231aaee2df186355ed3cb56f0deecbbef1832ed5d57514b53993bdc8f2"
ATTACHMENTS = {"a.limback", "a.bog1", "a.bog0", "a.limfront"}


def require(condition, message):
    if not condition:
        raise ValueError(message)


def pin(data):
    return {"sha256": digest(data), "bytes": len(data)}


def attachment_rows(parsed):
    rows = []
    seen = set()
    for attachment in parsed["attachments"]:
        name = attachment["name"]
        require(name not in seen, f"Repeated original attachment: {name}")
        seen.add(name)
        x, y, z = attachment["position"]
        # Retain the full original frame alongside the port mesh coordinate.
        rows.append({"name": name, "positionTrainz": attachment["position"],
                     "orientationTrainz": attachment["orientation"], "positionGl": [x, z, -y]})
    return rows


def verify_mesh_bank(path, originals, materials):
    data = path.read_bytes()
    require(struct.unpack_from("<4sII", data) == (b"TLCM", 1, len(originals)), "TLCM header differs")
    pos = 12
    checks = []
    for mesh_id, (source, authored) in enumerate(originals):
        nv, ni, material_id = struct.unpack_from("<III", data, pos)
        pos += 12
        require((nv, ni) == (len(source["verts"]), len(source["indices"])), "Projected mesh extent differs")
        expected = b"".join(struct.pack("<8f", x, z, -y, nx, nz, -ny, u, v)
                            for x, y, z, nx, ny, nz, u, v in source["verts"])
        require(data[pos:pos + 32 * nv] == expected, "Projected vertex, normal or UV words differ")
        pos += 32 * nv
        expected_indices = struct.pack(f"<{ni}I", *source["indices"])
        require(data[pos:pos + 4 * ni] == expected_indices, "Projected indices differ")
        pos += 4 * ni
        name_id, = struct.unpack_from("<I", data, pos)
        require(name_id == mesh_id, "Projected mesh name index differs")
        pos += 4
        require(materials[material_id]["name"] == authored["name"], "Projected mesh material owner differs")
        checks.append({"meshId": mesh_id, "vertexCount": nv, "indexCount": ni, "materialId": material_id,
                       "vertexWordSha256": digest(expected), "indexWordSha256": digest(expected_indices)})
    count, = struct.unpack_from("<I", data, pos)
    pos += 4
    require(count == len(originals), "TLCM names table extent differs")
    for mesh, _ in originals:
        length, = struct.unpack_from("<I", data, pos)
        pos += 4
        require(data[pos:pos + length] == mesh["name"].encode("utf-8"), "Projected mesh name differs")
        pos += length
    require(pos == len(data), "Unconsumed TLCM bytes")
    return checks


def texture_pixels(source, converter, member, binding, texture):
    parent = PurePosixPath(member).parent.as_posix()
    declaration = converter.texture_path(binding["path"], parent)
    require(declaration.endswith(".texture.txt"), "Tender texture declaration has a different source layout")
    fields = {}
    for line in source.read(declaration).decode("utf-8-sig").splitlines():
        key, found, value = line.partition("=")
        if found:
            fields[key.strip().lower()] = value.strip().strip('"')
    directory = PurePosixPath(declaration).parent
    primary = (directory / fields["primary"].replace("\\", "/")).as_posix().casefold()
    with Image.open(io.BytesIO(source.read(primary))) as image:
        expected = image.convert("RGBA")
    alpha = None
    if fields.get("alpha"):
        alpha = (directory / fields["alpha"].replace("\\", "/")).as_posix().casefold()
        with Image.open(io.BytesIO(source.read(alpha))) as mask:
            expected.putalpha(mask.getchannel("A") if "A" in mask.getbands() else mask.convert("L"))
    else:
        expected.putalpha(255)
    name = PurePosixPath(texture).name
    png = converter.images[name]
    require(name == digest(png) + ".png", "Wrong content-addressed texture")
    with Image.open(io.BytesIO(png)) as result:
        require(result.mode == "RGBA" and result.size == expected.size and result.tobytes() == expected.tobytes(),
                "Converted texture pixels differ from the declared primary or alpha input")
    return {"role": binding["type"], "reference": binding["path"], "amount": binding["amount"],
            "texture": texture, "declaration": declaration, "primary": primary, "alpha": alpha,
            "size": list(expected.size), "rgbaSha256": digest(expected.tobytes()), **pin(png)}


def prepare(cache, output, port_dll=None):
    require(not output.exists() and not output.resolve().is_relative_to(cache.resolve()),
            "Use a fresh private output outside the original archive cache")
    archive = cache / ARCHIVE_NAME
    require(digest(archive.read_bytes()) == ARCHIVE_SHA, "The original tender CDP hash differs")
    failures = []
    assets = list(scan_cdp(archive, failures))
    require(not failures and len(assets) == 1 and assets[0].key == KEY and assets[0].kind == "traincar",
            "The original tender CDP identity differs")
    with TemporaryDirectory(prefix=".daylight-tender-", dir=output.parent) as temp:
        work = Path(temp)
        private = work / "input"
        source = PreparedSource(assets[0], private / "tender")
        cfg = source.config
        config = source.read("config.chump")
        require(digest(config) == CONFIG_SHA and not any(k in cfg for k in ("script", "class")),
                "The original tender config differs")
        require(set(cfg["mesh-table"]) == {"default", "shadow"} and set(cfg["bogeys"]) == {"0"},
                "The original tender slots differ")
        converter = GarrattConversion(private)
        stage = work / "component"
        (stage / "textures").mkdir(parents=True)
        slots, originals, checked_textures = {}, [], {}
        untextured = set()
        for slot, auto_create, mesh_count in (("default", 1, 2), ("shadow", 0, 1)):
            declared = cfg["mesh-table"][slot]
            member = scalar(declared, "mesh").casefold()
            original = source.read(member)
            require(scalar(declared, "auto-create") == auto_create and
                    (slot != "default" or digest(original) == BODY_SHA), f"Exact {slot} source differs")
            label = f"daylight-tender/{slot}"
            parts, parsed, _ = converter.mesh(source, PurePosixPath("tender"), member, label, False)
            mounts = attachment_rows(parsed)
            require(len(parts) == mesh_count and
                    {row["name"] for row in mounts} == (ATTACHMENTS if slot == "default" else set()),
                    f"Exact source mesh count or attachments differ for {slot}")
            for part, mesh, chunk in zip(parts, flatten_mesh(parse_jirf(original), label), parsed["meshes"], strict=True):
                authored = chunk["material"]
                _, _, _, material_id = converter.meshes[part["meshId"]]
                material = converter.materials[material_id]
                originals.append((mesh, authored))
                if not authored["textures"]:
                    require(authored["name"].lower().endswith("m.notex"), "Unknown untextured material")
                    if material["texture"] is not None:
                        untextured.add(PurePosixPath(material["texture"]).name)
                        material["texture"] = None
                slot_bindings = []
                for binding in authored["textures"]:
                    role = binding["type"]
                    if role == 1:
                        texture = material["texture"]
                    else:
                        require(role == 9 and material.get("finish") is not None and
                                binding["amount"] == material["finish"]["amount"],
                                "The reflection role or strength differs")
                        texture = material["finish"]["texture"]
                    row = texture_pixels(source, converter, member, binding, texture)
                    checked_textures[texture] = row
                    slot_bindings.append(row)
                part["checkedTextures"] = slot_bindings
            slots[slot] = {"sourceMesh": member, "sourcePin": pin(original), "autoCreate": auto_create,
                           "parts": parts, "attachments": mounts}

        verified_names = {PurePosixPath(texture).name for texture in checked_textures}
        require(not converter.resolved_uvs and set(converter.images) == verified_names | untextured,
                "Unverified texture or UV substitution")
        for name in sorted(verified_names):
            (stage / "textures" / name).write_bytes(converter.images[name])
        mesh_file = stage / "meshes.bin"
        converter.mesh_file(mesh_file)
        comparison = verify_mesh_bank(mesh_file, originals, converter.materials)
        slot = cfg["bogeys"]["0"]
        receipt = {"schema": "trainzlab-daylight-body-component/1", "kuid": list(KEY),
                   "routeKuid": "946830:100004:0", "name": scalar(cfg, "username"),
                   "sourceArchive": {"name": ARCHIVE_NAME, **pin(archive.read_bytes())},
                   "sourceConfig": pin(config), "meshTable": slots,
                   "authoredMassKg": scalar(cfg, "mass"),
                   "requiredBogie": {"slot": 0, "kuid": list(config_key(slot["bogey"])),
                                     "reversed": scalar(slot, "reversed"), "attachment": "a.bog0"},
                   "requiredEngineSpec": list(config_key(cfg["enginespec"])),
                   "fullTraincarAdmitted": False, "meshes": pin(mesh_file.read_bytes()),
                   "materials": converter.materials, "meshComparison": comparison}
        write_json(stage / "geometry.json", receipt)
        if port_dll is not None:
            saved_fixture = work / "runtime-fixture"
            member = slots["default"]["sourceMesh"]
            model = saved_fixture / "original" / "body" / member
            model.parent.mkdir(parents=True)
            model.write_bytes(source.read(member))
            replay = subprocess.run(["pwsh", "-NoProfile", "-File",
                                     str(Path(__file__).with_name("probe_older_highland_daylight_tender98.ps1")),
                                     "-PortDll", str(port_dll.resolve()), "-Component", str(stage.resolve()),
                                     "-OriginalFixture", str(saved_fixture.resolve())],
                                    timeout=20, capture_output=True, text=True)
            require(replay.returncode == 0, replay.stderr)
            (stage / "managed-readback.json").write_text(replay.stdout, encoding="utf-8")
        stage.rename(output)
    return receipt


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("cache", type=Path)
    parser.add_argument("out", type=Path)
    parser.add_argument("--port-dll", type=Path)
    args = parser.parse_args()
    row = prepare(args.cache, args.out, args.port_dll)
    print(f"Verified {len(row['meshComparison'])} tender meshes and "
          f"{len(row['meshTable']['default']['attachments'])} attachment frames.")
