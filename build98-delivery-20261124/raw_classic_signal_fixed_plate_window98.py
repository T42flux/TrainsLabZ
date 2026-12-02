"""Check an authored fixed signal plate in normal inbox placement, Save and F2."""
import argparse
import hashlib
import json
from pathlib import Path
import shutil
import zipfile

from raw_classic_trackside_window98 import replace, source


HERE = Path(__file__).resolve().parent
FIXTURE = HERE / "authored-classic-signal-font-fixture98"
PEERS = HERE / "raw-classic-trackside-fixture98-r3"


def prepared_lifecycle(candidate, destination):
    prepared = PEERS / "prepared"
    peers = json.loads((prepared / "package.json").read_bytes())
    plate = json.loads((candidate / "package.json").read_bytes())
    signal, = plate["assets"]
    controls = [row for row in peers["assets"] if row["content"] != signal["content"]]
    files = {}
    for row in controls:
        for name in peers["members"]:
            if any(name.startswith(row[field] + "/") for field in ("folder", "converted")):
                files[name] = (prepared / name).read_bytes()
        descriptor = json.loads(files[row["converted"] + "/asset.json"])
        for material in descriptor["materials"]:
            name = material["texture"].removeprefix("addons/")
            files[name] = (prepared / name).read_bytes()
    for name in plate["members"]:
        value = (candidate / name).read_bytes()
        if name in files and files[name] != value:
            raise ValueError(f"Conflicting fixture member {name}")
        files[name] = value
    manifest = dict(schema=plate["schema"], assets=[*controls, signal], members={
        name: dict(size=len(value), sha256=hashlib.sha256(value).hexdigest()) for name, value in files.items()})
    with zipfile.ZipFile(destination, "x", compression=zipfile.ZIP_DEFLATED) as archive:
        archive.writestr("package.json", json.dumps(manifest, separators=(",", ":")).encode())
        for name, value in sorted(files.items()):
            archive.writestr(name, value)


def prepare(output, candidate=None):
    output.mkdir()
    if candidate is None:
        folder = output / "fixed-plate-signal"
        shutil.copytree(PEERS / "binary", folder)
        signal = next(path.parent for path in folder.rglob("config.chump") if "197173" in path.parent.name)
        shutil.copytree(FIXTURE / "fixed-plate", signal, dirs_exist_ok=True)
    else:
        prepared_lifecycle(candidate, output / "fixed-plate-signal.tlkuid")
    oracle = json.loads((PEERS / "oracle.json").read_bytes())
    plate = json.loads((FIXTURE / "fixture.json").read_bytes())
    oracle["fixedPlate"] = {field: plate[field] for field in ("width", "height", "rgbaSha256")}
    (output / "oracle.json").write_text(json.dumps(oracle, indent=2) + "\n", encoding="utf-8")

    runner = source
    runner = replace(runner, 'public static bool Enabled => Slot is "left" or "right";',
        'public static bool Enabled => Slot is "left" or "center" or "right";')
    runner = replace(runner, 'int x = work.Left + (Slot == "right" ? half : 0) + 12;',
        'int x = work.Left + (Slot == "center" ? half / 2 : Slot == "right" ? half : 0) + 12;')
    runner = replace(runner, '            var raw = Environment.GetEnvironmentVariable("B98_RAW_TRACKSIDE_PACKAGE")!;', '''            var loadedAssembly = typeof(AssetLoader).Assembly.Location;
            string loadedHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(loadedAssembly)));
            if (loadedHash != Environment.GetEnvironmentVariable("B98_FIXED_PLATE_DLL_SHA"))
                throw new InvalidOperationException("Unexpected loaded game assembly: " + loadedAssembly);
            Console.WriteLine("Loaded DLL " + loadedHash + " " + loadedAssembly);
            var raw = Environment.GetEnvironmentVariable("B98_RAW_TRACKSIDE_PACKAGE")!;''')
    if candidate is None:
        runner = replace(runner, "            File.Copy(raw, original);", "            CopyFixture(raw, original);")
        runner = replace(runner, '                !File.Exists(Path.Combine(state, "UserData", "editing", "kuid-inbox", sourceFile));',
            '                !Directory.Exists(Path.Combine(state, "UserData", "editing", "kuid-inbox", sourceFile));')
    else:
        runner = replace(runner, "Windows startup publishes all three exact raw Track Objects",
            "Windows startup publishes all three exact prepared Track Objects")
    runner = replace(runner, '            var model = (Matrix4)((System.Runtime.CompilerServices.ITuple)resolve.Invoke(', '''            var bodyBatch = (SceneryBatch)Get(signalSlot, "Batch")!;
            check("Surveyor binds the fixed plate's textured signal body", bodyBatch.Material.Texture is not null,
                new { bodyBatch.MeshName, bodyBatch.Material.Name });
            var model = (Matrix4)((System.Runtime.CompilerServices.ITuple)resolve.Invoke(''')
    runner = replace(runner, "                var host = (GslHost)Get(window, \"_gslHost\")!;", '''                var body = tracksideDriver.Assets.Placements[projected!.PlacementIndices.Single()];
                var bodyMesh = tracksideDriver.Assets.Meshes[body.MeshId];
                var bodyMaterial = tracksideDriver.Assets.Materials.Single(material => material.Id == bodyMesh.MaterialId);
                var image = tracksideDriver.Assets.Textures[bodyMaterial.Texture!];
                var plate = authored.RootElement.GetProperty("fixedPlate");
                string rgba = Convert.ToHexString(SHA256.HashData(image.Rgba)).ToLowerInvariant();
                check("Driver's reloaded signal body uses the exact authored fixed plate pixels",
                    image.Width == plate.GetProperty("width").GetInt32() && image.Height == plate.GetProperty("height").GetInt32() &&
                    rgba == plate.GetProperty("rgbaSha256").GetString(), new { bodyMesh.Name, image.Width, image.Height, rgba });
                var host = (GslHost)Get(window, "_gslHost")!;''')
    (output / "Probe.cs").write_text(runner, encoding="utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    parser.add_argument("--prepared-owner", type=Path)
    args = parser.parse_args()
    prepare(args.output, args.prepared_owner)
