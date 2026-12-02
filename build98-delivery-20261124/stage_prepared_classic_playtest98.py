"""Assemble an isolated Windows playtest from a stock candidate and verified Classic scenes."""

import argparse
from errno import EXDEV
from hashlib import sha256
import json
import os
from pathlib import Path, PurePosixPath
import re
from shutil import copyfile
import stat
from tempfile import TemporaryDirectory

from stage_inherited_candidate98 import walk_stage


def read(path):
    return json.loads(path.read_bytes())


def sha(path):
    digest = sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def member(root, relative):
    path = PurePosixPath(relative)
    if (not path.parts or path.is_absolute() or path.as_posix() != relative or
            any(part in {".", ".."} or re.search(r'[:\\<>"|?*]|[. ]$', part) for part in path.parts)):
        raise ValueError(f"Invalid stage member {relative!r}")
    current = root
    for part in path.parts:
        current /= part
        if current.lstat().st_file_attributes & stat.FILE_ATTRIBUTE_REPARSE_POINT:
            raise ValueError(f"Unexpected alias in scene data: {current}")
    if not current.is_file():
        raise ValueError(f"Missing file {current}")
    return current


def pinned(path, expected):
    actual = sha(path)
    if actual != expected:
        raise ValueError(f"Hash differs for {path}: {actual}")
    return actual


def iter_members(root):
    for directory, relative, _, files in walk_stage(root):
        for name in sorted(files):
            yield relative / name, directory / name


def link_route_member(source, target):
    try:
        os.link(source, target)
        return True
    except OSError as error:
        if error.errno != EXDEV and getattr(error, "winerror", None) != 17:
            raise
    copyfile(source, target)
    pinned(target, sha(source))
    return False


def stage(stock, output, plans, *, seal_android_content=False):
    stock, output = stock.resolve(strict=True), output.absolute()
    output = output.parent.resolve(strict=True) / output.name
    if output.exists() or output.is_relative_to(stock):
        raise ValueError("Use a new stage directory outside the stock candidate")
    package = read(stock / "package-manifest.json")
    if package.get("candidateOnly") is not True or package.get("assetRoot") != "TrainzResources":
        raise ValueError("Expected a private Windows candidate in the TrainzResources layout")
    game_sha = pinned(stock / "TrainzLab.dll", package["gameSha256"])
    for name in ("TrainzLab.exe", "TrainzLab.deps.json", "TrainzLab.runtimeconfig.json"):
        pinned(stock / name, package["desktopRuntimeSha256"][name])
    asset_root = Path(package["assetRoot"])
    base_assets = stock / asset_root
    base_manifest = base_assets / "manifest.json"
    manifest = read(base_manifest)
    registered = {entry["id"] for entry in manifest["maps"]}
    additions, editors, markers, archives, routes = {}, {}, {}, {}, []

    for plan_path in plans:
        plan_path = plan_path.resolve(strict=True)
        plan = read(plan_path)
        if plan["schema"] != "trainzlab-classic-playtest-input/1":
            raise ValueError(f"Unsupported playtest input at {plan_path}")
        scene = (plan_path.parent / plan["assets"]).resolve(strict=True)
        if output.is_relative_to(scene):
            raise ValueError("Use a new stage directory outside the prepared scene")
        map_id = plan["map"]
        if not re.fullmatch(r"[a-z0-9][a-z0-9-]*", map_id) or map_id in registered:
            raise ValueError(f"Invalid or already registered route ID {map_id!r}")
        map_dir = Path("maps") / map_id
        map_manifest = (map_dir / "manifest.json").as_posix()
        scene_manifest = member(scene, "manifest.json")
        entry, = (row for row in read(scene_manifest)["maps"] if row["id"] == map_id)
        if entry["path"] != map_manifest or (base_assets / map_dir).exists():
            raise ValueError(f"Prepared scene does not own {map_dir}")
        manifest_path = member(scene, map_manifest)
        map_sha = pinned(manifest_path, plan["mapSha256"])
        route = read(manifest_path)
        if route.get("id") != map_id or route["sourceRoute"]["kuid"] != plan["kuid"]:
            raise ValueError(f"Route identity differs in {manifest_path}")

        declaration_path = member(scene, (map_dir / "route-catalogues.json").as_posix())
        declaration_sha = pinned(declaration_path, plan["cataloguesSha256"])
        declaration = read(declaration_path)
        if declaration.get("schema") != "trainzlab-route-catalogues/1" or declaration.get("map") != map_id:
            raise ValueError(f"Route catalogue identity differs in {declaration_path}")
        for item in declaration["catalogues"].values():
            pinned(member(scene / map_dir, item["file"]), item["sha256"])
        for relative, expected in declaration.get("playtestSources", {}).items():
            if not Path(relative).is_relative_to(map_dir) and plan["sidecars"].get(relative) != expected:
                pinned(member(base_assets, relative), expected)
            pinned(member(scene, relative), expected)

        for relative, expected in plan["sidecars"].items():
            source = member(scene, relative)
            target = Path(relative)
            if target.parts[0] == "maps" or target == Path("manifest.json"):
                raise ValueError(f"A sidecar cannot own a route directory or registry: {target}")
            pinned(source, expected)
            installed = base_assets / target
            if installed.exists():
                pinned(member(base_assets, relative), expected)
            elif asset_root / target in additions:
                pinned(additions[asset_root / target], expected)
            else:
                additions[asset_root / target] = source
        for relative, source in iter_members(scene / map_dir):
            additions[asset_root / map_dir / relative] = source

        if plan.get("localFreeDrive", False) is True:
            if declaration.get("pending", {}):
                raise ValueError(f"Pending route catalogues for {map_id}")
            marker = asset_root / map_dir / "classic-free-drive.json"
            document = dict(schema="trainzlab-classic-free-drive/1", map=map_id, routeKuid=plan["kuid"],
                            manifestSha256=map_sha, cataloguesSha256=declaration_sha)
            existing = additions.pop(marker, None)
            if existing is not None and read(existing) != document:
                raise ValueError(f"Existing Free Drive marker disagrees with the verified scene: {existing}")
            markers[marker] = document

        for relative, expected in plan.get("editorDescriptors", {}).items():
            descriptor = member(scene, relative)
            target = asset_root / Path(relative)
            if not Path(relative).is_relative_to(map_dir) or target not in additions:
                raise ValueError(f"Editor descriptor does not belong to {map_id}: {relative}")
            pinned(descriptor, expected)
            document = read(descriptor)
            if document.get("schema") != "trainslabz-surveyor-content/1" or document.get("mapId") != map_id:
                raise ValueError(f"Editor descriptor identity differs in {descriptor}")
            registry_pin, = (row for row in document["files"] if row["path"] == "manifest.json")
            pinned(scene_manifest, registry_pin["sha256"])
            editors[target] = (document, registry_pin, expected)
            del additions[target]

        for archive, expected in plan.get("kuidPackages", {}).items():
            source = (plan_path.parent / archive).resolve(strict=True)
            if source.suffix.lower() != ".tlkuid":
                raise ValueError(f"Expected a prepared .tlkuid archive: {source}")
            pinned(source, expected)
            archives[expected] = source
        manifest["maps"].append(entry)
        registered.add(map_id)
        routes.append(dict(id=map_id, kuid=plan["kuid"], input=str(plan_path), mapSha256=map_sha,
                           cataloguesSha256=declaration_sha, sidecars=plan["sidecars"],
                           pendingCatalogues=declaration.get("pending", {})))

    skip = {Path("package-manifest.json"), asset_root / "manifest.json"}
    with TemporaryDirectory(prefix=".classic-playtest-", dir=output.parent) as temporary:
        pending = Path(temporary) / "stage"
        pending.mkdir()
        links = 0
        for relative, source in iter_members(stock):
            if relative in skip or relative.parts[0].lower() in {"userdata", "state", "playtest-state", "logs", "cache"}:
                continue
            target = pending / relative
            target.parent.mkdir(parents=True, exist_ok=True)
            os.link(source, target)
            links += 1
        route_links = 0
        route_copy_bytes = 0
        for relative, source in additions.items():
            target = pending / relative
            target.parent.mkdir(parents=True, exist_ok=True)
            if link_route_member(source, target):
                route_links += 1
            else:
                route_copy_bytes += target.stat().st_size
        state = pending / "playtest-state"
        if archives:
            inbox = state / "UserData/editing/kuid-inbox"
            inbox.mkdir(parents=True)
            for key, source in archives.items():
                destination = inbox / f"{key}.tlkuid"
                copyfile(source, destination)
                pinned(destination, key)
        staged_manifest = pending / asset_root / "manifest.json"
        staged_manifest.write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
        registry_sha = sha(staged_manifest)
        editor_receipts = {}
        for relative, (document, registry_pin, original_sha) in editors.items():
            registry_pin["sha256"] = registry_sha
            target = pending / relative
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_text(json.dumps(document, indent=2) + "\n", encoding="utf-8")
            editor_receipts[relative.as_posix()] = dict(sourceSha256=original_sha, stageSha256=sha(target))
        free_drive = {}
        for relative, document in markers.items():
            target = pending / relative
            target.write_text(json.dumps(document, indent=2) + "\n", encoding="utf-8")
            free_drive[relative.as_posix()] = sha(target)
        receipt = dict(schema="trainzlab-classic-playtest-stage/1", releaseEligible=False,
                       stage=str(output), stock=str(stock), compiledCandidate=package["compiledCandidate"],
                       gameSha256=game_sha, stockManifestSha256=sha(base_manifest),
                       stagedManifestSha256=registry_sha, routes=routes, editorDescriptors=editor_receipts,
                       freeDriveMarkers=free_drive,
                       stockHardlinks=links, routeHardlinks=route_links, routeCopies=len(additions) - route_links,
                       routeCopyBytes=route_copy_bytes, kuidPackages=sorted(archives))
        if seal_android_content:
            route_members = {relative.as_posix(): sha(source) for relative, source in additions.items()}
            route_members.update({relative: pins["stageSha256"] for relative, pins in editor_receipts.items()})
            route_members.update(free_drive)
            receipt["androidMembers"] = dict(sorted(route_members.items()))
        (pending / "local-playtest-receipt.json").write_text(json.dumps(receipt, indent=2) + "\n", encoding="utf-8")
        (pending / "RunLocalPlaytest.cmd").write_text(
            '@echo off\ncall "%~dp0Run.cmd" --state-dir "%~dp0playtest-state" %*\n', encoding="ascii")
        pending.rename(output)
    return receipt


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("stock", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("plans", type=Path, nargs="+")
    parser.add_argument("--seal-android-content", action="store_true",
                        help="Hash every prepared deployment member for an explicit private Android preview.")
    args = parser.parse_args()
    receipt = stage(args.stock, args.output, args.plans, seal_android_content=args.seal_android_content)
    if args.seal_android_content:
        pins = {key: value for key, value in receipt.items() if key != "androidMembers"}
        pins["androidMemberCount"] = len(receipt["androidMembers"])
        pins["receiptSha256"] = sha(args.output / "local-playtest-receipt.json")
        print(json.dumps(pins))
    else:
        print(json.dumps(receipt))
