"""Verify a matched Build 98 pair and optionally publish it after an isolated EXE smoke."""
import argparse
from hashlib import sha256
import json
import os
from pathlib import Path
import re
import shutil
import stat
import subprocess
import sys
from tempfile import TemporaryDirectory
import zipfile

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from readback_android_fresh_session98 import DESKTOP_ONLY, file_hash, read_metadata


RELEASE = "build-98"
VERSION = "0.9.8"
VERSION_CODE = 9800
PACKAGE = "org.trainslabz.game"
RUNTIME = {"TrainzLab.exe", "TrainzLab.dll", "TrainzLab.deps.json", "TrainzLab.runtimeconfig.json"}
GROUPS = {"sv96", "sessions", "derail", "smoke", "newroute", "boards", "svfix4"} | {
    f"{kind}-{route}"
    for kind in ("obj", "ts")
    for route in ("black-forest", "british-midlands", "usa-city-and-country", "outback-australia")
}
METADATA = ("android-bootstrap.json", "content-index.json", "content-package-map.json")


def check(condition, problem):
    if not condition:
        raise ValueError(problem)


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def write(path, value):
    with path.open("x", encoding="utf-8") as stream:
        json.dump(value, stream, indent=2)
        stream.write("\n")


def same_path(left, right):
    return Path(left).resolve() == Path(right).resolve()


def checked_result(path, *, inspected_dll_sha256=None):
    result = read(path)
    checks = result["checks"]
    check(result["passed"] is True and checks and all(row["ok"] is True for row in checks),
          f"Failed or empty result: {path}")
    if inspected_dll_sha256 is not None:
        check(result.get("inspectedDllSha256") == inspected_dll_sha256,
              "Android embedded inspection DLL hash differs from the signed readback")
    return len(checks)


def verify_regression(root, stage, game_hash, summary):
    rows = read(summary)
    check(isinstance(rows, list) and len(rows) == len(GROUPS) and {row["name"] for row in rows} == GROUPS,
          "A complete 15-group Windows regression summary is required")
    counts = {}
    results = set()
    for row in rows:
        path = Path(row["result"]).resolve()
        check(path not in results and path.name == "result.json", f"Repeated or invalid regression result: {path}")
        results.add(path)
        check(row["passed"] is True and row["candidateSha256"] == game_hash and not row["failed"],
              f"Regression group {row['name']} did not pass on {stage.name}")
        counts[row["name"]] = checked_result(path)
        check(row["checks"] == counts[row["name"]], f"Regression check count disagrees: {path}")
        execution = read(path.with_name("execution.json"))
        check(execution["exit"] == 0 and same_path(execution["candidate"], stage)
              and execution["assemblies"]["TrainzLab.dll"] == game_hash,
              f"Regression execution does not identify {stage.name}: {path}")
        guard = read(root / "artifacts/account-continuation83-20261030" / f"build97f10-{path.parent.name}" / "guard.json")
        check(guard["passed"] is True and guard["exit"] == 0, f"Regression guard failed: {path}")
    return counts


def inventory(stage):
    check(not (stage / "local-playtest-receipt.json").exists(),
          "A local playtest stage cannot be exported")
    def fail(error):
        raise error

    files = {}
    hashed = {}
    for directory, children, names in os.walk(stage, onerror=fail):
        children.sort()
        file_names = set(names)
        for name in children + sorted(names):
            path = Path(directory) / name
            relative = path.relative_to(stage)
            member = relative.as_posix()
            details = path.lstat()
            check(not stat.S_ISLNK(details.st_mode) and not
                  getattr(details, "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT,
                  f"Release stage contains an alias: {path}")
            check(".tzarc" not in name.casefold() and member.split("/")[0].casefold() not in
                  {"assets", "userdata", "state", "logs", "cache", "backups"},
                  f"Release stage contains a legacy or player-data path: {member}")
            if (name.casefold() == "prepared-runtime-origin98.json" and len(relative.parts) == 4 and
                    relative.parts[0].casefold() == "trainzresources" and relative.parts[1].casefold() == "maps"):
                raise ValueError(f"Release stage contains an installed user route: {member}")
            if name in file_names and member != "package-manifest.json":
                check(stat.S_ISREG(details.st_mode), f"Release stage contains a non-file: {path}")
                file_id = (details.st_dev, details.st_ino, details.st_size, details.st_mtime_ns)
                if not details.st_ino or file_id not in hashed:
                    hashed[file_id] = file_hash(path)
                files[member] = {"bytes": details.st_size, "sha256": hashed[file_id]}
    return files


def verify_blob_inventory(package, rows):
    expected = {"assets/content-blobs/" + row["Sha256"]: row["Bytes"] for row in rows.values()}
    actual = {entry.filename: entry.file_size for entry in package.infolist()
              if entry.filename.startswith("assets/content-blobs/") and not entry.is_dir()}
    check(actual == expected, "Signed APK content blob inventory differs from its declared map")


def verify_android(root, candidate, stage, runtime, files):
    prepared = candidate / "prepare-receipt.json"
    if prepared.is_file():
        check("privateRoutePairReceiptSha256" not in read(prepared),
              "A private Android route-pair candidate cannot be exported")
    signed_dir = candidate / "signed-r1"
    apk = signed_dir / f"{PACKAGE}-Signed.apk"
    readback = candidate / "readback-r1/result.json"
    check(apk.is_file() and readback.is_file(), f"Signed ARM64 candidate and readback required: {candidate}")
    signed = read(signed_dir / "candidate-only.json")
    result = read(readback)
    game_hash = runtime["TrainzLab.dll"]
    check(result["passed"] is True and result["sameSigner"] is True and
          result["surveyorBinaryInspectionPending"] is False and signed["sameSigningInputs"] is True and
          (result["versionName"], result["versionCode"]) == (VERSION, VERSION_CODE) and
          (signed["versionName"], signed["versionCode"]) == (VERSION, VERSION_CODE) and
          signed["apkBytes"] == apk.stat().st_size and same_path(signed["signedApk"], apk),
          "Android signer, version, signed package or embedded checks did not match")
    apk_hash = file_hash(apk)
    check(result["apkSha256"] == apk_hash, "Android signed readback APK hash differs")

    source_file = candidate / "source-manifest.json"
    source_hash = file_hash(source_file)
    source = read(source_file)
    checked = read(candidate / "shared-content-readback.json")
    expected_project = stage.with_name(stage.name.replace("stage-", "desktop-", 1)) / "Game93.csproj"
    check(source["desktopDllSha256"] == checked["windowsDllSha256"] == game_hash and
          (source["versionName"], source["versionCode"]) == (VERSION, VERSION_CODE) and
          same_path(source["desktopProject"], expected_project) and
          checked["sourceManifestSha256"] == source_hash and checked["checkedSources"] == len(source["sources"]),
          "Android source and shared-content receipts do not identify the selected desktop revision")
    guard_root = root / "artifacts/account-continuation83-20261030"
    tag = candidate.name.removeprefix("apk-candidate-")
    guard = read(guard_root / f"build93-apk-candidate-{tag}-build-package/guard.json")
    project = candidate / "files/src/Game/Android/ShellApp/TrainzLab.Android.Shell.csproj"
    check(guard["passed"] is True and guard["exit"] == 0 and
          any(arg.endswith("TrainzLab.Android.Shell.csproj") and same_path(arg, project) for arg in guard["command"]) and
          "-t:Package" in guard["command"] and f"-p:TrainsLabAndroidSourceManifestSha256={source_hash}" in guard["command"],
          "Android package build guard did not consume the verified Android source manifest")
    report = Path(result["surveyorBinaryReport"])
    expected_report = root / "artifacts/build97-fix10-20261123/runs" / (tag + "-embedded") / "result.json"
    check(same_path(report, expected_report), "Android embedded report does not belong to the signed candidate")
    embedded_count = checked_result(report, inspected_dll_sha256=result["gameDllSha256"])
    execution = read(report.with_name("execution.json"))
    check(execution["exit"] == 0 and same_path(execution["candidate"], stage) and
          execution["assemblies"]["TrainzLab.dll"] == game_hash,
          "Android embedded inspection used a different Windows stage")

    rows, index_hash, map_hash = read_metadata(candidate)
    check(len(rows) == result["logicalFiles"] == checked["sharedContentFiles"] and
          result["uniqueVerifiedBlobs"] == checked["checkedBlobs"] and
          checked["createSessionFiles"] > 0 and
          (index_hash, map_hash) == (checked["contentIndexSha256"], checked["packageMapSha256"]),
          "Android shared-content proof and signed content counts differ")
    installed = {("assets/" + name.removeprefix("TrainzResources/") if name.startswith("TrainzResources/") else name):
                 details for name, details in files.items()
                 if name.startswith(("TrainzResources/", "ui/", "gameplay/bridge/"))}
    omitted = installed.keys() - rows.keys()
    check(not (rows.keys() - installed.keys()) and omitted <= DESKTOP_ONLY and omitted == set(checked["desktopOnly"]),
          "Windows and Android declare different installed content paths")
    for name, row in rows.items():
        check(installed[name] == {"bytes": row["Bytes"], "sha256": row["Sha256"]},
              f"Windows and Android content differs: {name}")

    with zipfile.ZipFile(apk) as package:
        names = package.namelist()
        check(len(names) == len(set(names)), "Duplicate APK members")
        verify_blob_inventory(package, rows)
        check({member.split("/")[1] for member in names if member.startswith("lib/")} == {"arm64-v8a"} and
              "lib/arm64-v8a/libaot-TrainzLab.dll.so" in names, "Expected the ARM64 AOT release package")
        for name in METADATA:
            check(package.read("assets/" + name) == (candidate / "content-metadata" / name).read_bytes(),
                  f"Signed APK metadata differs from the matching candidate: {name}")
        game = package.read("assemblies/TrainzLab.dll")
        shell = package.read("assemblies/TrainzLab.Android.Shell.dll")
        check(game == (candidate / "readback-r1/TrainzLab.dll").read_bytes() and
              result["gameDllSha256"] == file_hash(candidate / "readback-r1/TrainzLab.dll"),
              "Signed APK managed game DLL differs from the inspected binary")
    return apk, dict(path=str(apk), apkSha256=apk_hash, bytes=apk.stat().st_size, versionCode=VERSION_CODE,
                     versionName=VERSION, packageId=PACKAGE, abi="arm64-v8a", signerMatches=True,
                     sourceManifestSha256=source_hash, contentIndexSha256=index_hash, packageMapSha256=map_hash,
                     gameDllSha256=result["gameDllSha256"], shellDllSha256=sha256(shell).hexdigest(),
                     sharedFiles=len(rows), embeddedSurveyorChecks=embedded_count, readback=str(readback))


def preflight(root, stage, candidate, revision, regression, handset=None, offline_approved=False):
    package_manifest = read(stage / "package-manifest.json")
    check(package_manifest == read(stage.with_suffix(".json")) and
          (package_manifest["compiledCandidate"], package_manifest["version"], package_manifest["build"],
           package_manifest["assetRoot"]) == (revision, VERSION, 98, "TrainzResources"),
          "Windows stage receipts do not identify the requested Build 98 revision")
    paths = read(stage / "config/paths.local.json")
    check(paths["assets"] == "../TrainzResources" and paths["compiled_bridge"] == "../gameplay/bridge",
          "Windows resource configuration differs from layout98-r2")
    runtime = {name: file_hash(stage / name) for name in sorted(RUNTIME)}
    check(runtime == package_manifest["desktopRuntimeSha256"] and
          runtime["TrainzLab.dll"] == package_manifest["gameSha256"], "Windows runtime changed since staging")
    check((candidate / "signed-r1" / f"{PACKAGE}-Signed.apk").is_file(),
          f"Signed ARM64 candidate missing: {candidate}")
    counts = verify_regression(root, stage, runtime["TrainzLab.dll"], regression)
    files = inventory(stage)
    check(all(files[name]["sha256"] == digest for name, digest in runtime.items()),
          "Windows runtime changed during release verification")
    apk, android = verify_android(root, candidate, stage, runtime, files)
    if handset is not None:
        receipt = read(handset)
        check(receipt["passed"] is True and receipt["apkSha256"] == android["apkSha256"],
              "Handset evidence does not identify the matching signed APK")
    return {
        "passed": True, "release": RELEASE, "revision": revision, "version": VERSION, "build": 98,
        "windows": {"stage": str(stage), "runtimeSha256": runtime, "regression": str(regression),
                    "regressionChecks": counts, "files": len(files)},
        "android": dict(android, phoneTested=handset is not None, handsetEvidence=str(handset) if handset else None,
                        offlineOnlyApproved=offline_approved),
    }, files, apk, package_manifest


def link_windows(stage, target, previous, files):
    copied = 0
    for member, details in files.items():
        old = previous / member
        if member.startswith("TrainzResources/") and not old.is_file():
            old = previous / "assets" / member.removeprefix("TrainzResources/")
        source = stage / member
        if old.is_file() and (old.stat().st_size == details["bytes"] and
                              (os.path.samefile(source, old) or file_hash(old) == details["sha256"])):
            source = old
        destination = target / member
        destination.parent.mkdir(parents=True, exist_ok=True)
        try:
            os.link(source, destination)
        except OSError as error:
            if getattr(error, "winerror", None) != 1142:  # NTFS hardlink limit
                raise
            shutil.copyfile(source, destination)
            copied += 1
        check(file_hash(destination) == details["sha256"], f"Prepared Windows file changed: {member}")
    return copied


def smoke_exe(root, windows, evidence, game_hash):
    tools = root / "tools/acceptance/run_bounded_root.py"
    script = root / "artifacts/build92-fix1-20261105/smoke_exe.py"
    subprocess.run([sys.executable, "-I", str(tools), "--out", str(evidence / "exe-guard"),
                    "--memory-mib", "4096", "--timeout", "90", "--", sys.executable, "-I",
                    str(script), str(windows), str(evidence / "exe-smoke")], check=True)
    result = read(evidence / "exe-smoke/result.json")
    check(result["passed"] is True and result["mainMenuReady"] is True and result["exit"] == 0 and
          same_path(result["command"][0], windows / "TrainzLab.exe") and result["gameSha256"] == game_hash and
          f"{VERSION} (build 98)" in result["windowTitle"], "Isolated Build 98 Windows EXE smoke failed")
    return result


def publish(root, stage, receipt, files, apk, manifest):
    check(receipt["android"]["phoneTested"] or receipt["android"]["offlineOnlyApproved"],
          "Matching handset evidence or explicit user approval of offline-only release is required")
    releases = (root / "releases").resolve(strict=True)
    prelauch = (root / "prelauch apk").resolve(strict=True)
    validation = stage.parent.resolve(strict=True)
    targets = (releases / RELEASE, prelauch / RELEASE, validation / f"{RELEASE}-delivery")
    check(not any(path.exists() or path.is_symlink() for path in targets), "Build 98 release destinations already exist")
    with TemporaryDirectory(prefix=f".{RELEASE}-", dir=validation) as directory:
        temporary = Path(directory)
        windows, android, evidence = [temporary / name for name in ("windows", "android", "evidence")]
        for path in (windows, android, evidence):
            path.mkdir()
        copied = link_windows(stage, windows, releases / "build-97-fix13", files)
        published_apk = android / "prelauch.apk"
        os.link(apk, published_apk)
        check(os.path.samefile(apk, published_apk) and file_hash(published_apk) == receipt["android"]["apkSha256"],
              "Prepared APK differs from the signed candidate")
        write(evidence / "windows-files.json", files)
        write(windows / "package-manifest.json",
              dict(manifest, release=RELEASE, label=RELEASE, candidateOnly=False, releaseExported=True,
                   files=len(files), filesSha256=file_hash(evidence / "windows-files.json"), copiedAtLinkLimit=copied,
                   phoneTested=receipt["android"]["phoneTested"]))
        smoke = smoke_exe(root, windows, evidence, receipt["windows"]["runtimeSha256"]["TrainzLab.dll"])
        receipt["windows"].update(path=str(targets[0]), copiedAtLinkLimit=copied, windowTitle=smoke["windowTitle"])
        receipt["android"]["path"] = str(targets[1] / published_apk.name)
        receipt["releaseExported"] = True
        write(evidence / "result.json", receipt)
        moved = []
        try:
            for source, target in zip((windows, android, evidence), targets):
                check(not target.exists() and not target.is_symlink(), f"Release destination already exists: {target}")
                source.rename(target)
                moved.append((source, target))
            final_apk = targets[1] / published_apk.name
            final_manifest = read(targets[0] / "package-manifest.json")
            check(final_manifest["releaseExported"] is True and
                  final_manifest["desktopRuntimeSha256"] == receipt["windows"]["runtimeSha256"] and
                  file_hash(targets[0] / "TrainzLab.dll") == receipt["windows"]["runtimeSha256"]["TrainzLab.dll"] and
                  os.path.samefile(apk, final_apk) and final_apk.stat().st_size == receipt["android"]["bytes"] and
                  read(targets[2] / "result.json") == receipt, "Published pair failed final readback")
        except BaseException:
            for source, target in reversed(moved):
                target.rename(source)
            raise
    return targets[2] / "result.json"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("revision", help="Compiled Windows revision, r98-479 or later")
    parser.add_argument("apk_tag", help="Tag passed to android_candidate98.py for the same revision")
    parser.add_argument("regression", type=Path, help="Complete same-stage Windows regression summary JSON")
    approval = parser.add_mutually_exclusive_group()
    approval.add_argument("--handset-evidence", type=Path, help="JSON with passed=true and apkSha256 for the tested APK")
    approval.add_argument("--offline-approved", action="store_true", help="Use only when the user explicitly approves export without a handset run")
    parser.add_argument("--publish", action="store_true", help="Run the isolated Windows EXE smoke and publish both packages")
    args = parser.parse_args()
    match = re.fullmatch(r"r98-([0-9]+)", args.revision)
    if not match or int(match[1]) < 479 or not re.fullmatch(r"[A-Za-z0-9][A-Za-z0-9_-]*", args.apk_tag):
        parser.error("Use r98-479 or later and a simple APK tag")
    if not __debug__:
        parser.error("Run without Python optimization so inherited metadata checks stay active")
    if args.publish and not (args.handset_evidence or args.offline_approved):
        parser.error("--publish requires matching handset evidence or explicit user approval of offline-only release")
    root = Path(__file__).resolve().parent.parent / "TrainsLabZ"
    validation = root / "artifacts/build93-validation-20261109"
    stage = (validation / f"stage-{args.revision}").resolve()
    candidate = (validation / f"apk-candidate-{args.apk_tag}").resolve()
    try:
        receipt, files, apk, manifest = preflight(root, stage, candidate, args.revision, args.regression.resolve(),
                                                  args.handset_evidence, args.offline_approved)
        if args.publish:
            print(publish(root, stage, receipt, files, apk, manifest))
        else:
            print(json.dumps(receipt, indent=2))
    except (AssertionError, KeyError, OSError, TypeError, ValueError, zipfile.BadZipFile, subprocess.CalledProcessError) as error:
        parser.exit(1, f"Build 98 release gate failed: {error or type(error).__name__}\n")


if __name__ == "__main__":
    main()
