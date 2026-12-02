"""Add the installed Classic turntable shapes to the older Highland private scene."""

import argparse
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory

from prepare_legacy_highland_ground_r62298 import KUID, MAP
from prepare_older_highland_scenery_r62498 import compact, write_tlsp
from stage_highland_scene_preparation98 import digest, link, read, write
from stage_older_highland_compounds98 import source_tables
from build57_attachments import read_tlsp


HERE = Path(__file__).resolve().parent
CATALOGUE = Path("catalog/driver-compound-models98")


def probe(dll, assets, result, log, verify=False):
    command = ["pwsh", "-NoProfile", "-File", str(HERE / "probe_older_highland_turntables98.ps1"),
               "-PortDll", str(dll), "-AssetRoot", str(assets), "-Output", str(result)]
    if verify:
        command.append("-Verify")
    with log.open("x", encoding="utf-8") as stream:
        completion = subprocess.run(command, stdout=stream, stderr=subprocess.STDOUT, timeout=50)
    if completion.returncode:
        raise RuntimeError("\n".join(log.read_text(encoding="utf-8", errors="replace").splitlines()[-12:]))
    return read(result)


def stage(preview, dll, output):
    if output.exists():
        raise FileExistsError("Choose a new private turntable preview")
    source_assets = preview / "TrainzResources"
    relative_map = Path("maps") / MAP
    source_map = source_assets / relative_map
    stock_root = Path(read(source_assets / "manifest.json")["catalog"]).resolve().parent.parent
    prior = read(preview / "receipt.json")
    if prior["mapKuid"] != KUID or prior["privateOnly"] is not True or prior["nativeCrossings"] != 0:
        raise ValueError("Expected the exact private older Highland compound preview")
    _, tables = source_tables(source_map)
    if tables != read(source_map / "special_records.json"):
        raise ValueError("Private turntable data differs from the original OBS and TRK")
    model_receipt = read(HERE / "driver-compound-models98-r2-receipt.json")
    if model_receipt["schema"] != "driver-compound-render-receipt/1":
        raise ValueError("Unknown installed compound model receipt")
    with TemporaryDirectory(dir=output.parent, prefix=".older-highland-turntables-") as scratch:
        workspace = Path(scratch)
        result = workspace / "preview"
        result.mkdir()
        assets = result / "TrainzResources"
        target = assets / relative_map
        replaced = {"scenery.bin", "scenery_assembly.json", "source_scenery.json", "special_records.json"}
        files = dict(prior["members"])
        for name, expected in files.items():
            if name not in {(relative_map / member).as_posix() for member in replaced}:
                link(source_assets / name, assets / name, expected)
        for name, expected in model_receipt["files"].items():
            relative = (CATALOGUE / name).as_posix()
            if relative in files:
                raise ValueError("An installed compound catalogue already occupies this preview")
            link(stock_root / relative, assets / relative, expected)
            files[relative] = expected

        # Resolve catalogue-relative slots through the compiled normal loader before
        # writing the assembled TLSP. This preserves the active catalogue mesh IDs.
        link(source_map / "scenery.bin", target / "scenery.bin", files[(relative_map / "scenery.bin").as_posix()])
        layout = probe(dll, assets, result / "turntable-layout.json", result / "turntable-layout.log")
        original_placed, names = read_tlsp((source_map / "scenery.bin").read_bytes())
        original_rows = read(source_map / "source_scenery.json")
        rows = {row["recordId"]: row for row in original_rows["records"]}
        assembly_path = source_map / "scenery_assembly.json"
        assembly = read(assembly_path) if assembly_path.exists() else dict(
            schema="source-scenery-assembly/1", assets={}, instances=[], unresolved=[])
        parts = [(row[0], row[1:4], row[4], row[6]) for row in original_placed]
        if len(parts) != prior["parts"] or layout["parts"] != len(parts) or any(row[5] != 1.0 for row in original_placed):
            raise ValueError("Private preview placement format or established extent changed")
        count = 0
        origins = {}
        for table in tables:
            identity, wire = table["recordId"], table["sourceKuid"]
            model = layout["models"][wire]
            held = model_receipt["entries"][wire]
            if (held["archive"] != "builtin/mobile-1.ja" or held["name"] != model["name"] or
                    [(part["file"], part["spinner"]) for part in held["parts"]] !=
                    [(part["file"], part["spinner"]) for part in model["parts"]] or
                    sum(part["spinner"] for part in model["parts"]) != 1):
                raise ValueError(f"Loaded stock model differs from its exact Classic source {wire}")
            name = model["name"]
            if name not in names:
                names.append(name)
            indices = rows[identity]["placementIndices"]
            if indices or table["kuid"] in assembly["assets"]:
                raise ValueError(f"Turntable model owner {identity} already has placements")
            for part in model["parts"]:
                indices.append(len(parts))
                parts.append((part["meshId"], table["position"], table["yawDeg"], names.index(name)))
            assembly["assets"][table["kuid"]] = dict(
                name=name, archive=held["archive"], sourceKuid=wire, meshes=model["parts"])
            table["deck_handle98"] = table["outlets"][-1]["handle"]
            origins[str(identity)] = dict(sourceKuid=wire, originalArchive=held["archive"],
                                          sourceMembers=held["sourceMembers"], placements=indices,
                                          deck=table["deck_handle98"], angles=held["authoredAngles"])
            count += len(indices)
        if count != 13:
            raise ValueError("The Classic turntable part census changed")

        next_scenery = workspace / "scenery.bin"
        write_tlsp(next_scenery, parts, names)
        old_blob = (source_map / "scenery.bin").read_bytes()
        if next_scenery.read_bytes()[12:12 + len(original_placed) * 28] != old_blob[12:12 + len(original_placed) * 28]:
            raise ValueError("Appending turntables changed an existing scenery placement")
        next_scenery.replace(target / "scenery.bin")
        compact(target / "source_scenery.json", original_rows)
        compact(target / "scenery_assembly.json", assembly)
        compact(target / "special_records.json", tables)
        actual = probe(dll, assets, result / "turntable-acquisition.json", result / "turntable-acquisition.log", verify=True)
        for name in replaced:
            files[(relative_map / name).as_posix()] = digest(target / name)
        proof = dict(prior)
        proof.pop("turntableShapeOwnersPending")
        proof["drawableActorCounts"] = {**prior["drawableActorCounts"], "bOtt": 2}
        write(result / "receipt.json", {
            **proof, "members": files, "parts": len(parts), "turntableModelOwners": origins,
            "turntableLinksAcquired": sum(map(len, prior["nativeTurntableOwners"].values())),
            "compiledAcquisition": actual["acquiredLinks"], "compiledDllSha256": actual["dllSha256"],
        })
        result.rename(output)
    print("Loaded both original Classic turntable shapes and acquired all 13 saved owner links.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for argument in ("preview", "dll", "output"):
        parser.add_argument(argument, type=Path)
    args = parser.parse_args()
    stage(args.preview.absolute(), args.dll.resolve(), args.output.absolute())
