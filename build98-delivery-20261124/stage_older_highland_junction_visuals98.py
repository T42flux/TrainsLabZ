"""Bind the two original stock lever modes in the older Highland private preview."""

import argparse
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory

from prepare_legacy_highland_ground_r62298 import KUID, MAP
from prepare_older_highland_scenery_r62498 import OBS_SHA, compact, write_tlsp
from stage_highland_scene_preparation98 import digest, link, read, write
from build57_attachments import read_tlsp


HERE = Path(__file__).resolve().parent
OWNER = "-1:100553"
WIRE = OWNER + ":127/bOnj"
REPLACED = ("scenery.bin", "scenery_assembly.json", "source_scenery.json", "source_attachments.json")


def probe(dll, assets, output, log, offset, verify=False):
    command = ["pwsh", "-NoProfile", "-File", str(HERE / "probe_older_highland_junction_visuals98.ps1"),
               "-PortDll", str(dll), "-AssetRoot", str(assets), "-Output", str(output), "-StockOffset", str(offset)]
    if verify:
        command.append("-Verify")
    with log.open("x", encoding="utf-8") as stream:
        completion = subprocess.run(command, stdout=stream, stderr=subprocess.STDOUT, timeout=50)
    if completion.returncode:
        raise RuntimeError("\n".join(log.read_text(encoding="utf-8", errors="replace").splitlines()[-12:]))
    return read(output)


def stage(preview, dll, output):
    if output.exists():
        raise FileExistsError("Choose a new private junction preview")
    assets = preview / "TrainzResources"
    relative = Path("maps") / MAP
    source = assets / relative
    prior = read(preview / "receipt.json")
    model = prior["models"][WIRE]
    stock = Path(read(assets / "manifest.json")["catalog"]).resolve().parent.parent
    donor = stock / "maps" / model["prototype"]
    visual = read(donor / "scenery_assembly.json")["assets"][OWNER]
    stock_mounts = {row["trackside"] for row in read(donor / "source_attachments.json")["instances"]
                    if row["kuid"] == OWNER and row.get("resolvedAsset", {}).get("configSha256") == model["configSha256"]}
    if (prior["mapKuid"] != KUID or prior["privateOnly"] is not True or prior["sourceObsSha256"] != OBS_SHA or
            prior["drawableActorCounts"]["bOnj"] != 69 or prior["turntableLinksAcquired"] != 13 or
            visual["archive"] != model["archive"] or visual["directory"] != model["geometry"] or
            visual["name"] != model["assetName"] or stock_mounts != {model["trackside"]}):
        raise ValueError("Owner, stock lever model or exact offset provenance changed")
    files_by_mode = [visual["meshTable"][f"mode{mode}"]["mesh"] for mode in (0, 1)]
    mesh_by_file = {row["file"]: row["meshId"] for row in visual["meshes"]}
    modes = [mesh_by_file[file] for file in files_by_mode]
    if modes[0:1] != model["meshes"] or modes != [292, 967]:
        raise ValueError("The exact installed lever mode chunks differ")

    with TemporaryDirectory(dir=output.parent, prefix=".older-highland-lever-") as scratch:
        workspace = Path(scratch)
        result = workspace / "preview"
        result.mkdir()
        target_assets = result / "TrainzResources"
        target = target_assets / relative
        files = dict(prior["members"])
        changes = {(relative / name).as_posix() for name in REPLACED}
        for name, expected in files.items():
            if name in changes:
                if digest(assets / name) != expected:
                    raise ValueError(f"Existing owner sidecar changed: {name}")
            else:
                link(assets / name, target_assets / name, expected)
        poses = probe(dll, assets, result / "junction-mounts.json", result / "junction-mounts.log", model["trackside"])
        scenery = read(source / "source_scenery.json")
        owners = {row["recordId"]: row for row in scenery["records"] if row["tag"] == "bOnj"}
        attachments = read(source / "source_attachments.json")
        mounts = {row["recordOffset"]: row for row in attachments["instances"] if row["tag"] == "bOnj"}
        assembly = read(source / "scenery_assembly.json")
        if OWNER in assembly["assets"]:
            raise ValueError("The existing scene already supplies the lever assembly")
        assembly["assets"][OWNER] = visual
        raw_placements = (source / "scenery.bin").read_bytes()
        old_parts, strings = read_tlsp(raw_placements)
        parts = [(row[0], row[1:4], row[4], row[6]) for row in old_parts]
        if len(parts) != prior["parts"] or any(row[5] != 1.0 for row in old_parts):
            raise ValueError("Established scenery placement count or scale changed")
        offsets = set()
        for pose in poses["mounts"]:
            owner = owners[pose["actor"]]
            mount = mounts[pose["recordOffset"]]
            if (owner["recordOffset"] != pose["recordOffset"] or owner["kuid"] != OWNER or
                    owner["placementIndices"] or mount["placementIndices"] or
                    (mount["handle"], mount["distance"], mount["forward"]) !=
                    (pose["sourceHandle"], pose["sourceDistance"], pose["sourceForward"])):
                raise ValueError("The compiled display frame lost its exact original lever owner")
            offsets.add(pose["recordOffset"])
            indices = [len(parts)]
            parts.append((modes[0], pose["position"], pose["yaw"], strings.index(visual["name"])))
            owner["placementIndices"] = indices
            mount.update(placementIndices=indices, assetName=visual["name"], trackside=model["trackside"],
                         resolvedPosition=pose["position"], center=pose["centre"], yaw=pose["yaw"],
                         positionSource="saved-track-coordinate-and-asset-offset")
        attachments["unresolved"] = [row for row in attachments["unresolved"] if row["recordOffset"] not in offsets]
        attachments["placedPieces"] += len(offsets)
        write_tlsp(target / "scenery.bin", parts, strings)
        end = 12 + len(old_parts) * 28
        if (target / "scenery.bin").read_bytes()[12:end] != raw_placements[12:end]:
            raise ValueError("Existing scenery or turntable placement bytes changed")
        compact(target / "scenery_assembly.json", assembly)
        compact(target / "source_scenery.json", scenery)
        compact(target / "source_attachments.json", attachments)
        result_row = probe(dll, target_assets, result / "junction-visuals.json", result / "junction-visuals.log",
                           model["trackside"], verify=True)
        for file in changes:
            files[file] = digest(target_assets / file)
        proof = dict(prior)
        proof["drawableActorCounts"] = {**prior["drawableActorCounts"], "bOnj": 71}
        proof["omittedByExactKuidAndClass"].pop(WIRE)
        write(result / "receipt.json", {
            **proof, "members": files, "parts": len(parts), "visualJunctions": result_row["visualDefinitions"],
            "junctionModeMeshes": modes, "stockJunctionAssemblySha256": digest(donor / "scenery_assembly.json"),
        })
        result.rename(output)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for argument in ("preview", "dll", "output"):
        parser.add_argument(argument, type=Path)
    args = parser.parse_args()
    stage(args.preview.absolute(), args.dll.resolve(), args.output.absolute())
