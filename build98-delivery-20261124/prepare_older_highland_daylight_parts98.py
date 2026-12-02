"""Prepare exact Coast Daylight passenger components in the existing mesh and KIN formats."""

import argparse
import math
from pathlib import Path, PurePosixPath
import struct
import subprocess
from tempfile import TemporaryDirectory
from xml.sax.saxutils import escape

from import_local_kuid98 import Conversion, config_key, flatten_mesh, parse_jirf, scalar, scan_cdp, write_json
from build55_crossing_anim import Kin
from build_vehicle_animation_resources74 import skeleton
from prepare_garratt_vehicle98 import GarrattConversion
from prepare_highland_profile4_roster98 import RosterConversion
from prepare_older_highland_daylight_tender98 import attachment_rows, pin, require, texture_pixels, verify_mesh_bank
from prepare_powered_vehicle98 import PreparedSource, digest


# Scope the source archives explicitly. Wire versions in the neighboring
# passenger-car configs are never rewritten to the available vendor versions.
SOURCES = {
    "truck": ((648132, 100575, 0), "bogey", "elehk77e1305.cdp",
              "725e996802df4bd6500b4d2c70c31c32a77a30ca8ec33af20dfb6825b0144d6a"),
    "chair": ((648132, 100583, 3), "traincar", "segpcmrk1278.cdp",
              "e1eb25806f87622301c1d988beb3733368869b555aeee91ba5052249159be30d"),
    "parlor": ((648132, 100582, 4), "traincar", "dnt657wk1274.cdp",
               "907b16951d0d774e42aeb211f78c39cdaadd8e3716a59759dd7e14cf6ac78f87"),
    "coupler": ((648132, 100204, 1), "bogey", "lwlngjdd1314.cdp",
                         "b9bc37940ced12278729b2d40c8e7bc83ecf307231148dd972f4129dd17f6489"),
    "corridor": ((648132, 100577, 1), "bogey", "n02bef4y1311.cdp",
                 "9ba6ad5fbe83f826193caf52a6e375bb894f9fa25039e9f1622ef99878fe6cd8"),
    "gs4-lead": ((591356, 100076, 0), "traincar", "lexp14qq1270.cdp",
                 "410b7a237c3a0eeffef23e9cffbbd0745c4712289777b107638a950705749fe5"),
    "gs4-middle": ((591356, 100078, 0), "bogey", "by0madmk1296.cdp",
                   "cf1d898a789454ae2802e4364d1c0926d9a6d561feb8b278b2820fc207aa5a45"),
    "gs4-front": ((59906, 50012, 1), "bogey", "highland-daylight-bogeys.cdp",
                  "2f8c8ecd39c785e7d07dfc33063df4c9433ea0455e19708c3455f70388647985"),
    "gs4-rear": ((59906, 50011, 1), "bogey", "highland-daylight-bogeys.cdp",
                 "2f8c8ecd39c785e7d07dfc33063df4c9433ea0455e19708c3455f70388647985"),
    "gs4-tender": ((59906, 50014, 1), "bogey", "highland-daylight-bogeys.cdp",
                   "2f8c8ecd39c785e7d07dfc33063df4c9433ea0455e19708c3455f70388647985"),
    "marker": ((200687, 111087, 2), "texture", "0g887shx1308.cdp",
               "49bf6950ab78c2d2eaf147ddf466b211c8feffcdff5c220e065bffea6057d2ec"),
}
BODY_PINS = {
    "gs4-lead": ("b4894e481429610bfd61c97c1846e20ccb612b5eb0d59281aed963d8e33cbd5a",
                 "f4dd75acfa8e20ab63a67e91638b649a2d48ac1294c6967f57656fef295b062c"),
    "chair": ("df5d00f000ca8eabc5e8d3fa1b40c9cab5863d4a59bfb8021cebbf4400f66fb7",
              "876b30f0bdf1ddb49614ce8bb45cc1f765b8d4ca33a26bd3d344e320ce51a3f3"),
    "parlor": ("fcb3cb42f86544d26a69d5fca84fdb3f514192ccc41fc779c9125dc4394f2759",
               "756b04fda8db5215ab1e1731a94368ec5854e1c6be167682577f56ab67e6cf2f"),
}


def verify_binding(asset, converter, source, binding, material):
    if binding["type"] == 1 or (binding["type"] == 3 and
                                binding["path"] == material["sourceBindings"][0]["path"]):
        texture = material["texture"]
    elif binding["type"] == 8 and "normalTexture" in material:
        texture = material["normalTexture"]
    else:
        finish = material.get("finish")
        require(binding["type"] == 9 and finish is not None and finish["amount"] == binding["amount"],
                "Unsupported authored texture role")
        texture = finish["texture"]
    return texture_pixels(asset, converter, source, binding, texture)


def build_managed_probe(work, port_dll, source_name="DaylightVehiclePartsReadback98.cs.txt"):
    work.mkdir()
    dll = port_dll.resolve()
    references = [dll, dll.with_name("OpenTK.Mathematics.dll")]
    items = "\n".join(f'<Reference Include="{path.stem}"><HintPath>{escape(str(path))}</HintPath></Reference>'
                      for path in references)
    (work / "DaylightReadback.csproj").write_text(f"""
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <OutputType>Exe</OutputType>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <UseSharedCompilation>false</UseSharedCompilation>
  </PropertyGroup>
  <ItemGroup>{items}</ItemGroup>
</Project>
""", encoding="utf-8")
    (work / "NuGet.Config").write_text("<configuration><packageSources><clear /></packageSources></configuration>",
                                      encoding="utf-8")
    source = Path(__file__).with_name(source_name)
    (work / "Program.cs").write_bytes(source.read_bytes())
    build = subprocess.run(["dotnet", "build", "-c", "Release", "--nologo", "-v:q"],
                           cwd=work, timeout=40, capture_output=True, text=True)
    require(build.returncode == 0, build.stdout + build.stderr)
    return work / "bin" / "Release" / "net8.0" / "DaylightReadback.dll"


def prepare(cache, component, output, port_dll=None):
    require(not output.exists() and not output.resolve().is_relative_to(cache.resolve()),
            "Use a fresh private component directory outside the original archive cache")
    key, kind, package, archive_pin = SOURCES[component]
    archive = cache / package
    archive_bytes = archive.read_bytes()
    require(digest(archive_bytes) == archive_pin, "The authorized source CDP hash differs")
    failures = []
    rows = list(scan_cdp(archive, failures))
    expected_keys = ({(59906, content, 1) for content in (50011, 50012, 50014)}
                     if package == "highland-daylight-bogeys.cdp" else {key})
    require(not failures and len(rows) == len(expected_keys) and
            {row.key for row in rows} == expected_keys and all(row.kind == kind for row in rows),
            "The original component CDP identity differs")
    source, = (row for row in rows if row.key == key)
    with TemporaryDirectory(prefix=".daylight-component-", dir=output.parent) as folder:
        work = Path(folder)
        extracted = work / "source"
        stage = work / "component"
        (stage / "textures").mkdir(parents=True)
        asset = PreparedSource(source, extracted / "asset")
        cfg = asset.config
        config_data = asset.read("config.chump")
        if kind == "texture":
            require(not cfg.get("kuid-table"), "The exact marker gained external dependencies")
            member = scalar(cfg, "texture")
            conversion = Conversion(extracted / "asset")
            texture = conversion.texture(member)
            source = {"type": "texture", "amount": None, "path": member}
            checked = texture_pixels(asset, conversion, "config.chump", source, texture)
            filename = PurePosixPath(texture).name
            (stage / "textures" / filename).write_bytes(conversion.images[filename])
            result = {"schema": "trainzlab-daylight-marker-component/1", "kuid": list(key),
                      "sourceArchive": {"name": package, **pin(archive_bytes)}, "sourceConfig": pin(config_data),
                      "binding": checked}
            write_json(stage / "texture.json", result)
            stage.rename(output)
            return result
        default_member = scalar(cfg["mesh-table"]["default"], "mesh").casefold()
        if component in BODY_PINS:
            require((digest(config_data), digest(asset.read(default_member))) == BODY_PINS[component],
                    "Exact passenger config or default mesh differs")
        converter = RosterConversion(extracted) if component == "coupler" else GarrattConversion(extracted)
        models, slots, clips = {}, {}, {}
        originals, authored_textures, unused_white = [], set(), set()
        for slot, declared in cfg["mesh-table"].items():
            member = scalar(declared, "mesh").casefold()
            require(member.endswith(".im") and "mesh-asset" not in declared,
                    f"Unproved external or non-IM mesh slot {slot}")
            source_geom = asset.read(member)
            if member not in models:
                label = f"daylight/{component}/{slot}"
                parts, parsed, mesh_sha = converter.mesh(asset, PurePosixPath("asset"), member, label, True)
                for part, mesh, chunk in zip(parts, flatten_mesh(parse_jirf(source_geom), label),
                                             parsed["meshes"], strict=True):
                    authored = chunk["material"]
                    material = converter.materials[converter.meshes[part["meshId"]][3]]
                    originals.append((mesh, authored))
                    if not authored["textures"]:
                        require(authored["name"].lower().endswith("m.notex"), "Unknown untextured material")
                        if material["texture"] is not None:
                            unused_white.add(PurePosixPath(material["texture"]).name)
                            material["texture"] = None
                    checked = [verify_binding(asset, converter, member, binding, material)
                               for binding in authored["textures"]]
                    authored_textures.update(PurePosixPath(row["texture"]).name for row in checked)
                    part["checkedTextures"] = checked
                    if "bumpTangents" in part:
                        binding = part["bumpTangents"]
                        tangents = b"".join(struct.pack("<3f", x, z, -y) for x, y, z in chunk["geom"]["tangents"])
                        offset = binding["offset"]
                        require(len(tangents) == binding["count"] * 12 and
                                converter.bump_bank[offset:offset + len(tangents)] == tangents,
                                "The projected bump tangent words differ")
                        binding["sha256"] = digest(tangents)
                models[member] = {"sourcePin": pin(source_geom), "parts": parts,
                                  "attachments": attachment_rows(parsed)}
                require(mesh_sha == models[member]["sourcePin"]["sha256"], "Source mesh changed during conversion")
            declared_clip = scalar(declared, "anim", None)
            if kind == "bogey" and slot == "default" and declared_clip is None and "anim.kin" in asset.files:
                declared_clip = "anim.kin"
            if declared_clip is not None:
                clip_member = declared_clip.casefold()
                data = asset.read(clip_member)
                kin = Kin(data)
                bones = skeleton(source_geom)
                parents = {part["parent"] for part in models[member]["parts"] if part["parent"] is not None}
                require(kin.info["version"] == 100 and kin.info["fps"] > 0 and len(kin.frames) == kin.info["frames"]
                        and all(parents <= frame.keys() for frame in kin.frames)
                        and parents <= {bone["name"] for bone in bones},
                        f"Clip does not match source rigid model {slot}")
                filename = f"{slot}.kin"
                (stage / filename).write_bytes(data)
                clips[slot] = {"member": clip_member, "file": filename, **pin(data), "frames": len(kin.frames),
                               "fps": kin.info["fps"], "bones": bones, "rigidParents": sorted(parents)}
            slots[slot] = {"sourceMesh": member, "authored": declared}

        require(not converter.resolved_uvs and set(converter.images) == authored_textures | unused_white,
                "Unverified source texture or UV substitution")
        for filename in sorted(authored_textures):
            (stage / "textures" / filename).write_bytes(converter.images[filename])
        bank = stage / "meshes.bin"
        converter.mesh_file(bank)
        comparison = verify_mesh_bank(bank, originals, converter.materials)
        dependencies = {name: list(config_key(value)) for name, value in cfg.get("kuid-table", {}).items()}
        bogies = cfg.get("bogeys", {})
        if bogies:
            default_names = {frame["name"] for frame in models[default_member]["attachments"]}
            require(all(f"a.bog{slot}" in default_names for slot in bogies), "Bogie slot lacks its authored frame")
            require(all(list(config_key(row["bogey"])) in dependencies.values() for row in bogies.values()),
                    "Bogie KUID not in exact dependency table")
        cycle = scalar(cfg, "animdist", None)
        if component == "truck":
            require(not dependencies and set(clips) == {"default"} and cycle is not None and
                    math.isfinite(cycle) and cycle > 0, "Truck has unsupported dependency or clip layout")
        elif kind == "bogey":
            require(cycle is None or math.isfinite(cycle), "Invalid original bogie animation distance")
        script = scalar(cfg, "script", None)
        result = {"schema": "trainzlab-daylight-vehicle-component/1", "routeKuid": "946830:100004:0",
                  "kuid": list(key), "kind": kind, "sourceArchive": {"name": package, **pin(archive_bytes)},
                  "sourceConfig": pin(config_data), "models": models, "slots": slots, "animationDistanceM": cycle,
                  "clips": clips, "materials": converter.materials, "meshes": pin(bank.read_bytes()),
                  "meshComparison": comparison, "requiredDependencies": dependencies, "originalBogies": bogies,
                  "bodyScript": {"member": script, **pin(asset.read(script.casefold()))} if script else None,
                  "massKg": scalar(cfg, "mass", None), "fullTraincarAdmitted": False}
        tangent_bank = getattr(converter, "bump_bank", None)
        if tangent_bank:
            (stage / "bump_tangents.bin").write_bytes(tangent_bank)
            result["bumpTangents"] = pin(tangent_bank)
        write_json(stage / "geometry.json", result)
        if port_dll is not None:
            # Existing binary ATCH loader verifies each model against its exact
            # digest. Use temporary source members and keep the private output small.
            source_fixture = work / "runtime" / "original" / "body"
            for member in models:
                path = source_fixture / member
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_bytes(asset.read(member))
            probe = build_managed_probe(work / "probe", port_dll)
            replay = subprocess.run(["dotnet", str(probe.resolve()), str(stage.resolve()), str((work / "runtime").resolve())],
                                    timeout=25, capture_output=True, text=True)
            require(replay.returncode == 0, replay.stderr)
            (stage / "managed-readback.json").write_text(replay.stdout, encoding="utf-8")
        stage.rename(output)
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("cache", type=Path)
    parser.add_argument("component", choices=SOURCES)
    parser.add_argument("out", type=Path)
    parser.add_argument("--port-dll", type=Path)
    args = parser.parse_args()
    prepared = prepare(args.cache, args.component, args.out, args.port_dll)
    if args.component == "marker":
        print(f"Verified the Daylight red marker, {prepared['binding']['size']} decoded pixels.")
    else:
        print(f"Verified {args.component}, {len(prepared['meshComparison'])} meshes and {len(prepared['clips'])} exact clips.")
