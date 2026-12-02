"""Seal an already prepared runtime map as a folder for Imported Content."""

import argparse
import json
from pathlib import Path
import re
from shutil import copyfile
from tempfile import TemporaryDirectory

from stage_prepared_classic_playtest98 import iter_members, member, pinned, read, sha


def prepare(plan_path, output):
    plan_path = plan_path.resolve(strict=True)
    plan = read(plan_path)
    if plan["schema"] != "trainzlab-classic-playtest-input/1":
        raise ValueError("Expected a prepared route plan")
    assets = (plan_path.parent / plan["assets"]).resolve(strict=True)
    map_id = plan["map"]
    map_dir = Path("maps") / map_id
    manifest = member(assets, (map_dir / "manifest.json").as_posix())
    map_sha = pinned(manifest, plan["mapSha256"])
    if read(manifest)["sourceRoute"]["kuid"] != plan["kuid"]:
        raise ValueError("Prepared route has a different source KUID")
    catalogues = member(assets, (map_dir / "route-catalogues.json").as_posix())
    catalogue_sha = pinned(catalogues, plan["cataloguesSha256"])
    editors = plan.get("editorDescriptors", {})
    originals = {(map_dir / relative).as_posix(): source for relative, source in iter_members(assets / map_dir)}
    for relative, expected in (plan["sidecars"] | editors).items():
        original = member(assets, relative)
        pinned(original, expected)
        originals[relative] = original

    companions = {}
    for archive, digest in plan.get("kuidPackages", {}).items():
        source = (plan_path.parent / archive).resolve(strict=True)
        if source.suffix.lower() != ".tlkuid" or not re.fullmatch("[a-f0-9]{64}", digest):
            raise ValueError(f"Invalid companion package declaration: {archive}")
        if source.stat().st_size > 256 * 1024 * 1024:
            raise ValueError(f"Companion archive exceeds the portable package size limit: {archive}")
        pinned(source, digest)
        relative = (map_dir / "companion-packages" / f"{digest}.tlkuid").as_posix()
        if relative in originals:
            pinned(originals[relative], digest)
        originals[relative] = source
        companions[relative] = digest

    parent = output.parent.resolve(strict=True)
    output = parent / output.name
    if output.exists() or output.is_relative_to(assets):
        raise ValueError("Use a new folder outside the prepared assets")
    with TemporaryDirectory(prefix=".scene-package-", dir=parent) as temp:
        pending = Path(temp) / "scene"
        pending.mkdir()
        files = {}
        for relative, source in sorted(originals.items()):
            target = pending / relative
            target.parent.mkdir(parents=True, exist_ok=True)
            copyfile(source, target)
            files[relative] = pinned(target, sha(source))
        if plan.get("localFreeDrive", False):
            if read(catalogues).get("pending"):
                raise ValueError("Free Drive requires completed route catalogues")
            relative = (map_dir / "classic-free-drive.json").as_posix()
            marker = pending / relative
            wanted = dict(schema="trainzlab-classic-free-drive/1", map=map_id, routeKuid=plan["kuid"],
                          manifestSha256=map_sha, cataloguesSha256=catalogue_sha)
            if marker.exists() and read(marker) != wanted:
                raise ValueError("Existing Free Drive marker disagrees with the source plan")
            marker.write_text(json.dumps(wanted) + "\n", encoding="utf-8")
            files[relative] = sha(marker)
        receipt = dict(schema="trainzlab-prepared-runtime-scene/1", map=map_id, routeKuid=plan["kuid"], files=files)
        if companions:
            if any(files[path] != digest for path, digest in companions.items()):
                raise ValueError("Companion package changed during preparation")
            receipt["companionPackages"] = sorted(companions)
        if editors:
            receipt.update(editors=sorted(editors), sourceRegistrySha256=sha(member(assets, "manifest.json")))
        (pending / "scene.json").write_text(json.dumps(receipt, indent=2) + "\n", encoding="utf-8")
        pending.rename(output)
    return {"package": str(output), "hash": sha(output / "scene.json"), "files": len(files)}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("plan", type=Path)
    parser.add_argument("out", type=Path)
    args = parser.parse_args()
    print(json.dumps(prepare(args.plan, args.out)))
