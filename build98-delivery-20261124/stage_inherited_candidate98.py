"""Stage a Windows test revision while retaining tested content by hardlink."""

import argparse
import errno
from hashlib import sha256
import json
import os
from pathlib import Path
import re
import shutil
import stat


def inherit_file(source, target):
    try:
        os.link(source, target)
        return True
    except OSError as error:
        if error.errno != errno.EMLINK and getattr(error, 'winerror', None) != 1142:
            raise
    with source.open('rb') as original, target.open('xb') as copy:
        shutil.copyfileobj(original, copy)
    with source.open('rb') as original, target.open('rb') as copy:
        while True:
            chunk = original.read(1024 * 1024)
            if chunk != copy.read(1024 * 1024):
                raise ValueError(f'Inherited copy differs from {source}')
            if not chunk:
                break
    return False


def walk_stage(base):
    """Walk a stage without following or staging reparse points."""
    pending = [base]
    while pending:
        source = pending.pop()
        relative = source.relative_to(base)
        dirs, files = [], []
        with os.scandir(source) as listing:
            for entry in listing:
                attributes = entry.stat(follow_symlinks=False).st_file_attributes
                if attributes & stat.FILE_ATTRIBUTE_REPARSE_POINT:
                    raise ValueError(f"Unexpected alias in inherited test content: {relative / entry.name}")
                (dirs if entry.is_dir(follow_symlinks=False) else files).append(entry.name)
        # Preserve the caller's os.walk-style in-place pruning of data owners.
        yield source, relative, dirs, files
        pending.extend(source / name for name in reversed(dirs))


STOCK_RUNTIME_SPLINES98 = Path("prebuilt/runtime-splines98")


def stock_runtime_spline_members98(source, manifest_sha):
    manifest_path = source / "package.json"
    manifest_data = manifest_path.read_bytes()
    if sha256(manifest_data).hexdigest() != manifest_sha:
        raise ValueError(f"The stock runtime spline manifest differs from its pin: {manifest_path}")
    document = json.loads(manifest_data)
    if document.get("schema") != "trainzlab-prepared-kuid/1" or not document.get("members"):
        raise ValueError(f"Invalid stock runtime spline package: {manifest_path}")
    files = {"package.json": {"size": len(manifest_data), "sha256": manifest_sha}}
    listed = set(files)
    for name, row in document["members"].items():
        folded = name.casefold()
        if folded in listed or any(part in ("", ".", "..") or "\\" in part or ":" in part
                                   for part in name.split("/")):
            raise ValueError(f"Invalid stock runtime spline package member: {name!r}")
        listed.add(folded)
        data = (source / name).read_bytes()
        if len(data) != row["size"] or sha256(data).hexdigest() != row["sha256"]:
            raise ValueError(f"Stock runtime spline member differs from its pin: {name}")
        files[name] = row
    return [{"path": (STOCK_RUNTIME_SPLINES98 / name).as_posix(),
             "bytes": row["size"], "sha256": row["sha256"]} for name, row in sorted(files.items())]


def install_stock_runtime_splines98(assets, source, manifest_sha, rows):
    if (assets / STOCK_RUNTIME_SPLINES98).exists():
        raise ValueError("The destination already contains a stock runtime spline package")
    for row in rows:
        destination = assets / row["path"]
        destination.parent.mkdir(parents=True, exist_ok=True)
        member = source / Path(row["path"]).relative_to(STOCK_RUNTIME_SPLINES98)
        data = member.read_bytes()
        if len(data) != row["bytes"] or sha256(data).hexdigest() != row["sha256"]:
            raise ValueError(f"Stock runtime spline member changed during publication: {member}")
        with destination.open("xb") as stream:
            stream.write(data)
    return {"manifestSha256": manifest_sha, "members": rows}


def stage(root, revision, previous, regenerate_fresh_sessions=False, replace_original_splines=False,
          replace_surveyor_scenery=False, exclude_legacy_stock_alias=False, replace_track_objects=False,
          install_baseboard_edges=False, install_r350_content=False, install_compounds=False,
          install_industry_runtime=False, install_desktop_native_font=False, install_map_marker_textures=False,
          install_desktop_release_runtime=False, install_imported_content_art=False, driver_vehicle_types=None,
          stock_runtime_splines=None):
    if not all(re.fullmatch(r"r98-\d+", tag) for tag in (revision, previous)) or revision == previous:
        raise ValueError("Distinct Build 98 revisions are required")
    base, target = root / f"stage-{previous}", root / f"stage-{revision}"
    manifest = json.loads((base / "package-manifest.json").read_bytes())
    if manifest.get("compiledCandidate") != previous or manifest.get("candidateOnly") is not True:
        raise ValueError("The source stage is not the exact requested test candidate")
    if sha256((base / "TrainzLab.dll").read_bytes()).hexdigest() != manifest["gameSha256"]:
        raise ValueError("The source candidate DLL differs from its receipt")
    if stock_runtime_splines is not None:
        if "stockRuntimeSplines98" in manifest or (base / manifest["assetRoot"] / STOCK_RUNTIME_SPLINES98).exists():
            raise ValueError("The source stage already contains a stock runtime spline package")
        package_folder, manifest_sha = stock_runtime_splines
        stock_package = Path(package_folder).resolve(strict=True)
        stock_rows = stock_runtime_spline_members98(stock_package, manifest_sha)
    if int(revision.rsplit("-", 1)[1]) >= 350:
        paths = json.loads((base / "config/paths.local.json").read_bytes())
        if manifest["assetRoot"] != "TrainzResources" or paths["assets"] != "../TrainzResources":
            raise ValueError("Build 98 exports require the canonical TrainzResources layout")
    built = root / f"desktop-{revision}/bin/Release/net8.0"
    runtime_files = {"TrainzLab.dll": sha256((built / "TrainzLab.dll").read_bytes()).hexdigest()}
    release_deps = None
    install_desktop_release_runtime = install_desktop_release_runtime or "desktopRuntimeSha256" in manifest
    if install_desktop_release_runtime:
        deps = json.loads((built / "TrainzLab.deps.json").read_bytes())
        app_library = "TrainzLab/0.9.8"
        if manifest["version"] != "0.9.8" or manifest["build"] != 98 or app_library not in deps["libraries"]:
            raise ValueError("Windows build output and stage must both identify as 0.9.8 / Build 98")
        # The staged deps manifest supplies the native packages absent from Game93.csproj.
        inherited_deps = json.loads((base / "TrainzLab.deps.json").read_bytes())
        for target_name, inherited_target in inherited_deps["targets"].items():
            target_deps = deps["targets"][target_name]
            for package, entry in inherited_target.items():
                if "runtimeTargets" not in entry and "native" not in entry:
                    continue
                name, version = package.rsplit("/", 1)
                deps["libraries"][package] = inherited_deps["libraries"][package]
                target_deps[package] = entry
                target_deps[app_library]["dependencies"][name] = version
        release_deps = (json.dumps(deps, indent=2) + "\n").encode("utf-8")
        runtime_files["TrainzLab.deps.json"] = sha256(release_deps).hexdigest()
        for name in ("TrainzLab.exe", "TrainzLab.runtimeconfig.json"):
            runtime_files[name] = sha256((built / name).read_bytes()).hexdigest()
        manifest["desktopRuntimeSha256"] = runtime_files
    from prepare_fresh_session_bundles98 import USA_FRESH_REVISION, stage_verified_routes, stage_verified_usa

    target.mkdir()
    count = 0
    copied = []
    if driver_vehicle_types is not None:
        from stage_driver_vehicle_types98 import MEMBER as driver_types_member, install as install_driver_types

        driver_types_overlay = Path(manifest['assetRoot']) / driver_types_member
    else:
        driver_types_overlay = None
    for source, relative, dirs, files in walk_stage(base):
        dest = target / relative
        dest.mkdir(exist_ok=True)
        if replace_original_splines and relative.parts and relative.parts[-1] == "catalog":
            dirs[:] = [name for name in dirs if name != "surveyor-splines98"]
        if replace_surveyor_scenery and relative.parts and relative.parts[-1] == "catalog":
            dirs[:] = [name for name in dirs if name != "surveyor-scenery98"]
        if replace_track_objects and relative.parts and relative.parts[-1] == "catalog":
            dirs[:] = [name for name in dirs if name != "track-objects98"]
        for name in files:
            if driver_types_overlay is not None and relative / name == driver_types_overlay:
                continue
            if relative == Path(".") and (name in runtime_files or name == "package-manifest.json"):
                continue
            if exclude_legacy_stock_alias and relative.parts[-2:] == ("catalog", "surveyor-stock98") and name == "mobile-447264-100007.dat":
                continue
            if regenerate_fresh_sessions and (
                "fresh-session" in relative.parts or name in {"create-session.json", "create-session-placement-index.json"}
                or name.startswith("compiled-sessions-create-")
            ):
                continue
            if inherit_file(source / name, dest / name):
                count += 1
            else:
                copied.append((relative / name).as_posix())
    for name in runtime_files:
        if name == "TrainzLab.deps.json":
            (target / name).write_bytes(release_deps)
        else:
            if inherit_file(built / name, target / name):
                count += 1
            else:
                copied.append(name)
    manifest.update(stage=str(target), inheritedContent=str(base), compiledCandidate=revision,
                    gameSha256=runtime_files["TrainzLab.dll"], hardlinkedFiles=count, linkLimitCopies=copied)
    if driver_vehicle_types is not None:
        previous_driver_types = manifest.get('driverVehicleTypes', {}).get('bytes', 0)
        members = install_driver_types(target / manifest['assetRoot'], driver_vehicle_types)
        manifest['driverVehicleTypes'] = members
        manifest['overlayBytes'] += members['bytes'] - previous_driver_types
    if install_baseboard_edges and "baseboardEdgeTextures" not in manifest:
        from stage_baseboard_edge_textures98 import install

        members = install(target / manifest["assetRoot"])
        manifest["baseboardEdgeTextures"] = members
        manifest["overlayBytes"] += sum(member["bytes"] for member in members)
    if install_r350_content and "r350SurveyorContent" not in manifest:
        from stage_surveyor_catalogue98 import install_r350_content as install_surveyor_content

        members = install_surveyor_content(target / manifest["assetRoot"])
        manifest["r350SurveyorContent"] = members
        manifest["overlayBytes"] += sum(member["bytes"] for pack in members for member in pack["files"])
    if install_compounds and "originalCompoundContent" not in manifest:
        from stage_surveyor_catalogue98 import install_compound_surveyor_content

        members = install_compound_surveyor_content(target / manifest["assetRoot"])
        manifest["originalCompoundContent"] = members
        manifest["overlayBytes"] += sum(member["bytes"] for pack in members for member in pack["files"])
    if install_industry_runtime and "driverIndustryRuntime" not in manifest:
        member = Path("catalog/driver-industry-runtime98.json.gz")
        data = Path(__file__).with_name(member.name).read_bytes()
        digest = sha256(data).hexdigest()
        if digest != "fc46e6f3952b5375951ffe3f3130cbd2a1836a06dd47a2fe60c4df36d2cd11c9":
            raise ValueError("The Driver industry catalogue differs from the verified source")
        with (target / manifest["assetRoot"] / member).open("xb") as stream:
            stream.write(data)
        manifest["driverIndustryRuntime"] = {"path": member.as_posix(), "bytes": len(data), "sha256": digest}
        manifest["overlayBytes"] += len(data)
    if install_desktop_native_font and "desktopNativeGlyphAtlas" not in manifest:
        member = Path("ui/hud_android_native_hd98.png")
        data = Path(__file__).with_name(member.name).read_bytes()
        digest = sha256(data).hexdigest()
        if digest != "1ee8a9eb3d49cae9dc4599df13a3c19dcec7de1017966f1ad58fac844941e2ef":
            raise ValueError("The desktop glyph atlas differs from the verified source")
        with (target / manifest["assetRoot"] / member).open("xb") as stream:
            stream.write(data)
        manifest["desktopNativeGlyphAtlas"] = {"path": member.as_posix(), "bytes": len(data), "sha256": digest}
        manifest["overlayBytes"] += len(data)
    if install_map_marker_textures and "mapMarkerTextures" not in manifest:
        artwork = Path(__file__).with_name("map-marker-art98")
        provenance = json.loads((artwork / "hud_map_markers-provenance.json").read_bytes())
        members = []
        for surface in provenance["surfaces"]:
            name = surface["asset"]
            data = (artwork / name).read_bytes()
            digest = sha256(data).hexdigest()
            if name not in {"hud_map_trigger.png", "hud_map_trackmark.png"} or digest != surface["pngSha256"]:
                raise ValueError(f"Unexpected map marker texture: {name}")
            member = Path("ui") / name
            with (target / member).open("xb") as stream:
                stream.write(data)
            members.append({"path": member.as_posix(), "bytes": len(data), "sha256": digest})
        manifest["mapMarkerTextures"] = members
        manifest["overlayBytes"] += sum(member["bytes"] for member in members)
    if install_imported_content_art:
        published = manifest.setdefault("importedContentArt", [])
        by_name = {row["path"]: row for row in published}
        packs = [("imported-content-art-r513", "2bbecb1a854c0eba952ec67840f9b0a759bbb178102cfbf722cf3431e48d67a0")]
        if int(revision.rsplit("-", 1)[1]) >= 514:
            packs.append(("imported-category-art98", "0bbc173ec3ec245c6460365ff27fa36774a69402fe2aa35ca3cc70d951889eee"))
        for folder, expected in packs:
            art = Path(__file__).with_name(folder)
            receipt = (art / "receipt.json").read_bytes()
            if sha256(receipt).hexdigest() != expected:
                raise ValueError("Imported Content art differs from the verified source receipt")
            for row in json.loads(receipt)["members"]:
                name = row["path"]
                destination = target / "ui" / name
                previous_row = by_name.get(name)
                data = (destination if previous_row else art / name).read_bytes()
                if len(data) != row["bytes"] or sha256(data).hexdigest() != row["sha256"]:
                    raise ValueError(f"Imported Content sprite changed: {name}")
                if previous_row is None:
                    with destination.open("xb") as stream:
                        stream.write(data)
                    published.append(row)
                    by_name[name] = row
                    manifest["overlayBytes"] += len(data)
    revision_number = int(revision.rsplit("-", 1)[1])
    previous_number = int(previous.rsplit("-", 1)[1])
    assets = target / manifest["assetRoot"]
    if stock_runtime_splines is not None:
        manifest["stockRuntimeSplines98"] = install_stock_runtime_splines98(assets, stock_package, manifest_sha, stock_rows)
        manifest["overlayBytes"] += sum(row["bytes"] for row in stock_rows)
    new_cohorts = []
    if regenerate_fresh_sessions:
        new_cohorts = stage_verified_routes(assets, install=True, include_usa=revision_number >= USA_FRESH_REVISION)
        manifest["freshSessionSources"] = new_cohorts
    elif previous_number < USA_FRESH_REVISION <= revision_number:
        new_cohorts = [stage_verified_usa(assets, install=True)]
        manifest.setdefault("freshSessionSources", []).extend(new_cohorts)
    manifest["overlayBytes"] += sum(cohort["newBytes"] for cohort in new_cohorts)
    manifest["hardlinkedFiles"] += sum(cohort["linkedFiles"] for cohort in new_cohorts)
    for path in (target / "package-manifest.json", target.with_suffix(".json")):
        path.write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(manifest))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("root", type=Path)
    parser.add_argument("revision")
    parser.add_argument("previous")
    parser.add_argument("--regenerate-fresh-sessions", action="store_true")
    parser.add_argument("--replace-original-splines", action="store_true")
    parser.add_argument("--replace-surveyor-scenery", action="store_true")
    parser.add_argument("--exclude-legacy-stock-alias", action="store_true")
    parser.add_argument("--replace-track-objects", action="store_true")
    parser.add_argument("--install-baseboard-edges", action="store_true")
    parser.add_argument("--install-r350-content", action="store_true")
    parser.add_argument("--install-compounds", action="store_true")
    parser.add_argument("--install-industry-runtime", action="store_true")
    parser.add_argument("--install-desktop-native-font", action="store_true")
    parser.add_argument("--install-map-marker-textures", action="store_true")
    parser.add_argument("--install-desktop-release-runtime", action="store_true")
    parser.add_argument("--install-imported-content-art", action="store_true")
    parser.add_argument("--driver-vehicle-types", type=Path)
    parser.add_argument("--stock-runtime-splines", nargs=2, metavar=("FOLDER", "MANIFEST_SHA256"))
    args = parser.parse_args()
    stage(args.root.resolve(strict=True), args.revision, args.previous, args.regenerate_fresh_sessions,
          args.replace_original_splines, args.replace_surveyor_scenery, args.exclude_legacy_stock_alias,
          args.replace_track_objects, args.install_baseboard_edges, args.install_r350_content, args.install_compounds,
          args.install_industry_runtime, args.install_desktop_native_font, args.install_map_marker_textures,
          args.install_desktop_release_runtime, args.install_imported_content_art, args.driver_vehicle_types,
          args.stock_runtime_splines)
