"""Verify layout98-r2 Android content against a Windows stage or replay the r349 repair."""
import argparse
from collections import Counter
from hashlib import sha256
import json
import os
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parent))

from android_blob_compaction98 import declared_content_blobs
from android_fresh_session_content98 import fresh_session_members98


# These five geometry packs are rebuilt from the packaged route data. The HD
# detail atlas is the Windows glyph raster. Android builds its own via Canvas.
DESKTOP_ONLY = {
    "assets/prepared-geometry/british-midlands-merged.bin",
    "assets/prepared-geometry/british-midlands-path.bin",
    "assets/prepared-geometry/british-midlands-spatial.bin",
    "assets/prepared-geometry/rosworth-vale-sp2-path.bin",
    "assets/prepared-geometry/rosworth-vale-sp2-spatial.bin",
    "assets/ui/hud_android_native_hd98.png",
}


def file_hash(path, verified=None):
    digest = sha256()
    with path.open("rb") as stream:
        before = os.fstat(stream.fileno()) if verified is not None else None
        identity = None
        if before is not None and before.st_ino:
            identity = (before.st_dev, before.st_ino, before.st_size,
                        before.st_mtime_ns, before.st_ctime_ns)
            previous = verified.get(identity)
            if previous is not None:
                return previous
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(chunk)
        result = digest.hexdigest()
        if identity is not None:
            after = os.fstat(stream.fileno())
            if identity != (after.st_dev, after.st_ino, after.st_size, after.st_mtime_ns, after.st_ctime_ns):
                raise ValueError(f"File changed while verifying Android package inputs: {path}")
            verified[identity] = result
    return result


def stage_asset_member(payload, logical):
    return payload / "TrainzResources" / logical.removeprefix("assets/")


def read_metadata(candidate):
    root = candidate / "content-metadata"
    index_bytes = (root / "content-index.json").read_bytes()
    package_bytes = (root / "content-package-map.json").read_bytes()
    index = json.loads(index_bytes)
    package = json.loads(package_bytes)
    bootstrap = json.loads((root / "android-bootstrap.json").read_bytes())
    index_sha = sha256(index_bytes).hexdigest()
    package_sha = sha256(package_bytes).hexdigest()
    assert bootstrap["ContentSha256"] == package["ContentIndexSha256"] == index_sha
    assert bootstrap["PackageMapSha256"] == package_sha
    assert bootstrap["MaximumContentBytes"] == sum(row["Bytes"] for row in index["Files"])
    assert index["AssetRoot"] == "assets"
    rows = {row["Path"]: row for row in index["Files"]}
    blobs = {row["Path"]: row for row in package["Files"]}
    assert len(rows) == len(index["Files"]) == len(blobs) == len(package["Files"])
    assert rows.keys() == blobs.keys()
    for name, row in rows.items():
        blob = blobs[name]
        assert blob == dict(row, Blob="content-blobs/" + row["Sha256"])
    physical = [name.replace("assets/", "TrainzResources/", 1) if name.startswith("assets/") else name for name in rows]
    assert len({name.casefold() for name in physical}) == len(physical)
    assert {name.split("/", 1)[0] for name in physical} == {"TrainzResources", "ui", "gameplay"}
    return rows, index_sha, package_sha


def readback_stage(stage, candidate, output):
    """Read back the actual package inputs for the specified desktop revision."""
    # This stage and its Android providers reuse many physical files by hardlink.
    # Check every path, reusing a complete read only for the same opened file.
    verified = {}
    rows, index_sha, package_sha = read_metadata(candidate)
    source_bytes = (candidate / "source-manifest.json").read_bytes()
    source_sha = sha256(source_bytes).hexdigest()
    manifest = json.loads(source_bytes)
    receipt = json.loads((candidate / "prepare-receipt.json").read_bytes())
    assert receipt["sourceManifestSha256"] == source_sha
    assert receipt["contentIndexSha256"] == index_sha
    assert receipt["contentMapSha256"] == package_sha
    assert receipt["logicalFiles"] == len(rows)

    desktop_manifest = json.loads((stage / "package-manifest.json").read_bytes())
    desktop_sha = file_hash(stage / "TrainzLab.dll", verified)
    assert desktop_manifest["gameSha256"] == manifest["desktopDllSha256"] == desktop_sha
    assert desktop_manifest["version"] == manifest["versionName"]
    assert desktop_manifest["assetRoot"] == "TrainzResources"
    paths = json.loads((stage / "config/paths.local.json").read_bytes())
    assert paths["assets"] == "../TrainzResources"
    assert paths["compiled_bridge"] == "../gameplay/bridge"

    for row in manifest["sources"]:
        assert file_hash(Path(row["source"]), verified) == row["sha256"], row["target"]
        materialized = candidate / "files/src/Game" / row["target"]
        if materialized.is_file():
            assert file_hash(materialized, verified) == row["sha256"], materialized

    installed = {}
    for physical, logical in (("TrainzResources", "assets"), ("ui", "ui"), ("gameplay/bridge", "gameplay/bridge")):
        directory = stage / physical
        for path in directory.rglob("*"):
            if path.is_file():
                installed[logical + "/" + path.relative_to(directory).as_posix()] = path
    extra_mobile = rows.keys() - installed.keys()
    omitted = installed.keys() - rows.keys()
    unexpected_omissions = omitted - DESKTOP_ONLY
    assert not extra_mobile, f"Android-only content paths: {sorted(extra_mobile)}"
    assert not unexpected_omissions, f"Missing Android content paths: {sorted(unexpected_omissions)}"

    fresh = fresh_session_members98(stage, stage_asset_member)
    assert fresh, "No Create Session cohorts found"
    for entry in fresh:
        path = entry["destination"]
        assert path in rows and rows[path]["Sha256"] == entry["sha256"], path

    project = candidate / "files/src/Game/Android/ShellApp/TrainzLab.Android.Shell.csproj"
    providers = declared_content_blobs(project, lambda path: path.read_text(encoding="utf-8-sig"))
    checked_blobs = set()
    for name, row in rows.items():
        digest = row["Sha256"]
        path = installed[name]
        assert path.stat().st_size == row["Bytes"] and file_hash(path, verified) == digest, name
        if digest not in checked_blobs:
            provider = providers["content-blobs/" + digest]
            assert provider.stat().st_size == row["Bytes"] and file_hash(provider, verified) == digest, provider
            checked_blobs.add(digest)

    result = dict(windowsDllSha256=desktop_sha, sourceManifestSha256=source_sha,
                  contentIndexSha256=index_sha, packageMapSha256=package_sha,
                  checkedSources=len(manifest["sources"]), sharedContentFiles=len(rows),
                  checkedBlobs=len(checked_blobs), createSessionFiles=len(fresh),
                  desktopOnly=sorted(omitted))
    output.write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(result, indent=2))


def stage_members(stage):
    members = fresh_session_members98(stage, stage_asset_member)
    result = {row["destination"]: row for row in members}
    assert len(result) == len(members) == 66
    return result


def main(candidate, output):
    here = Path(__file__).absolute().parent
    artifacts = here.parent / "TrainsLabZ/artifacts"
    layout = artifacts / "build98-layout-20261128"
    stage = layout / "stage-layout98-r2"
    r349 = artifacts / "build93-validation-20261109/stage-r98-349"
    baseline = layout / "apk-candidate-layout98-r2-android"
    prior, prior_sha, _ = read_metadata(baseline)
    updated, index_sha, map_sha = read_metadata(candidate)
    expected = stage_members(stage)
    r349_members = stage_members(r349)
    assert {path: row["sha256"] for path, row in expected.items()} == {
        path: row["sha256"] for path, row in r349_members.items()}
    windows = {"assets/" + member.relative_to(stage / "TrainzResources").as_posix()
               for member in (stage / "TrainzResources").rglob("*") if member.is_file()}
    assert windows - prior.keys() == expected.keys()
    assert updated.keys() - prior.keys() == expected.keys()
    assert all(updated[name] == row for name, row in prior.items())
    assert windows == {path for path in updated if path.startswith("assets/")}

    source_bytes = (candidate / "source-manifest.json").read_bytes()
    source_sha = sha256(source_bytes).hexdigest()
    source_receipt = json.loads((candidate / "prepare-receipt.json").read_bytes())
    assert source_receipt["sourceManifestSha256"] == source_sha
    assert source_receipt["contentIndexSha256"] == index_sha
    assert source_receipt["contentMapSha256"] == map_sha
    sources = json.loads(source_bytes)["sources"]
    for row in sources:
        assert sha256(Path(row["source"]).read_bytes()).hexdigest() == row["sha256"], row["target"]
    partial_name = "Android/Integration/VerifiedContentDeployment.AppFolders98.cs"
    partial, = [row for row in sources if row["target"] == partial_name]
    assert partial["sha256"] == sha256((layout / "sources/android" / Path(partial_name).name).read_bytes()).hexdigest()
    android = candidate / "files/src/Game/Android"
    activity = (android / "ShellApp/AndroidShellActivity.cs").read_text(encoding="utf-8")
    for token in ("VerifiedContentDeployment.DeployAppFolders", "StateDir=userData", "TRAINZLAB_LEGACY_STATE",
                  'Path.Combine(userData,"logs","gameplay.log")'):
        assert token in activity

    project = android / "ShellApp/TrainzLab.Android.Shell.csproj"
    providers = declared_content_blobs(project, lambda path: path.read_text(encoding="utf-8-sig"))
    old_digests = {row["Sha256"] for row in prior.values()}
    added = []
    for path, member in sorted(expected.items()):
        row = updated[path]
        digest = member["sha256"]
        assert row["Sha256"] == digest
        assert row["Bytes"] == Path(member["file"]).stat().st_size
        assert sha256(providers["content-blobs/" + digest].read_bytes()).hexdigest() == digest
        route = next(route for route in ("black-forest", "british-midlands", "outback-australia") if route in path)
        added.append(dict(route=route, path=path, bytes=row["Bytes"], sha256=digest))
    unique = {row["sha256"]: row["bytes"] for row in added}
    unique_new = {digest: size for digest, size in unique.items() if digest not in old_digests}
    result = dict(
        baselineIndexSha256=prior_sha, updatedIndexSha256=index_sha, updatedPackageMapSha256=map_sha,
        updatedSourceManifestSha256=source_sha, checkedSources=len(sources),
        upgradedLayoutPartialSha256=partial["sha256"], baselineEntries=len(prior), updatedEntries=len(updated),
        addedEntries=len(added), byRoute=dict(Counter(row["route"] for row in added)),
        unchangedPriorEntries=len(prior), remainingWindowsOnlyResources=len(windows - updated.keys()),
        physicalDestinationsUnique=True, blobsReferencedByAdditions=len(unique), newContentBlobs=len(unique_new),
        addedLogicalBytes=sum(row["bytes"] for row in added), newBlobBytes=sum(unique_new.values()), additions=added,
    )
    output.write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({key: value for key, value in result.items() if key != "additions"}, indent=2))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("candidate", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--stage", type=Path, help="Verify the matching stage instead of replaying the r349 fix")
    args = parser.parse_args()
    if args.stage is None:
        main(args.candidate, args.output)
    else:
        readback_stage(args.stage, args.candidate, args.output)
