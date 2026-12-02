"""Carry verified stock textures and optional command data into a private Classic scene."""

import argparse
from pathlib import Path
from tempfile import TemporaryDirectory

from stage_baseboard_edge_textures98 import DIRECTORY, TEXTURES
from stage_highland_scene_preparation98 import digest, link, read, write


def stage(preview, stock, output, commands=False, native_runtime=False):
    if output.exists():
        raise FileExistsError("Choose a fresh private renderer fixture")
    receipt = read(preview / "receipt.json")
    if receipt["schema"] != "trainzlab-classic-scene-preview/1" or receipt["privateOnly"] is not True:
        raise ValueError("Expected a verified private Classic scene")

    members = dict(receipt["members"])
    source = preview / "TrainzResources"
    slug = Path(receipt["route"])
    if slug.name != str(slug) or slug.name in (".", ".."):
        raise ValueError("Invalid private Classic route name")
    relative = Path("maps") / slug
    manifest_path = relative / "manifest.json"
    with TemporaryDirectory(dir=output.parent, prefix=".classic-render-") as scratch:
        candidate = Path(scratch) / "fixture"
        assets = candidate / "TrainzResources"
        for name, pin in members.items():
            path = Path(name)
            if path.is_absolute() or path.drive or ".." in path.parts:
                raise ValueError("Invalid private scene member")
            if not native_runtime or path != manifest_path:
                link(source / path, assets / path, pin)
        required = {DIRECTORY / name: pin for name, pin in TEXTURES.items()}
        lighting = stock / "lighting"
        if (lighting / "profiles-v2.json").is_file():
            for file in sorted(lighting.rglob("*")):
                path = file.relative_to(stock)
                if file.is_file() and path.as_posix() not in members:
                    required[path] = digest(file)
        if commands or native_runtime:
            required[Path("ui/command_catalog.json")] = "2dd0f560da298e1c4fb9293b0ab4648cfcaf71197e8671b610b928ff3dc4a4eb"
        if native_runtime:
            required[Path("backend/physics_parameters.json")] = "ee4ea708699eea6ee410c75209f46600007d742b2cdd96433439535dd31ec3ee"
            required[Path("physics/product-queues-v1.json")] = "58be95897ad0203707a5fece778cbb068e559e5773fa915cf64dc9dcf85201eb"
            required[Path("backend/track-direction-assets-v1.json")] = "f90b0617ed1b3706dcac66f0a3d408626667e8d07147b17f7b7a6acd20d143e1"
            required[Path("backend/track-trigger-ranges83.json")] = "7d5b8ac92788b4af094c0af0e5efe3e03c524780506501cbc35e495d3192688d"
            required[Path("backend/junction-trigger-ranges83.json")] = "e9899277b977eb199a848368b5e9fc95428ff35af49dd13f43047b3b82163cd6"
            required[Path("sounds/engine-policy-v1.json")] = "2e77e4effa4862362a2f8959c63f1c421556f8b9366ec0c18aaeb0aa7f272675"
            required[Path("physics/steam_runtime_metadata.json")] = "963eee3d1058a1e31c09f0a1d8587279908dba562fa5f326d2c0ebf05abee1bf"
            required[Path("physics/traincar-shape-v1.json")] = "8ec7bbc49789d2c850781295612ad1af71c062a5ebd540892776b854270979a5"
            required[Path("physics/bogie-ground-v1.json")] = "fae6d451a8f0d909b38d34d0874cca6fbf1d40331c01c59668c65d61aff8062b"
            required[Path("physics/derail-spark.png")] = "f6d3e96b03970d010be56c51f333840d36a441fa17cb95322288c622d49fb77f"
            required[Path("catalog/cab_control_sources.json")] = "c555bd2ec0045cba36b6c5ca33b000999b91af9cad1fad6b78130071b6791ab0"
        for path, pin in required.items():
            existing = members.get(path.as_posix())
            if existing is not None:
                if existing != pin:
                    raise ValueError(f"Private fixture disagrees with stock component: {path}")
                continue
            link(stock / path, assets / path, pin)
            members[path.as_posix()] = pin
        if native_runtime:
            original_manifest = source / manifest_path
            if digest(original_manifest) != members[manifest_path.as_posix()]:
                raise ValueError("The private source manifest differs")
            manifest = read(original_manifest)
            names = manifest["externalMapNames98"]
            if (manifest["sourceRoute"] != {"kuid": receipt["mapKuid"], "config": "native-source/route"} or
                names["manifestSha256"] != members[(relative / "external-map-names.json").as_posix()]):
                raise ValueError("The private name catalogue belongs to a different route")
            pins = {name: members[(relative / name).as_posix()]
                    for name in ("source_scenery.json", "source_attachments.json")}
            if "junctionSourceMembers" in names and names["junctionSourceMembers"] != pins:
                raise ValueError("The source junction pins differ")
            names["junctionSourceMembers"] = pins
            write(assets / manifest_path, manifest)
            members[manifest_path.as_posix()] = digest(assets / manifest_path)
        write(candidate / "receipt.json", {**receipt, "members": members})
        candidate.rename(output)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("preview", type=Path)
    parser.add_argument("stock_resources", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--commands", action="store_true")
    parser.add_argument("--native-runtime", action="store_true")
    args = parser.parse_args()
    stage(args.preview.absolute(), args.stock_resources.absolute(), args.output.absolute(), args.commands, args.native_runtime)
