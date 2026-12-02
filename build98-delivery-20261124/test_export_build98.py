"""Exercise the paired release gate headlessly with tiny stand-in package files."""
from pathlib import Path
from io import BytesIO
from tempfile import TemporaryDirectory
from unittest import TestCase, main
from unittest.mock import patch
import os
import sys
import zipfile

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import export_build98 as export


class TestMatchedRelease(TestCase):
    def setUp(self):
        self.temp = TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name).resolve()
        self.stage = self.root / "artifacts/build93-validation-20261109/stage-r98-479"
        self.candidate = self.stage.with_name("apk-candidate-r98-479-test")
        self.signed = self.candidate / "signed-r1"
        self.apk = self.signed / f"{export.PACKAGE}-Signed.apk"
        self.guard_root = self.root / "artifacts/account-continuation83-20261030"
        self.release = self.root / "releases/build-98"
        self.appload = self.root / "prelauch apk/build-98"
        self.delivery = self.stage.parent / "build-98-delivery"
        self.previous = self.release.with_name("build-97-fix13")
        self.appload.parent.mkdir()
        self.handset = self.root / "handset.json"

        for path in export.RUNTIME:
            self.put(self.stage / path, path.encode())
        runtime = {path: export.file_hash(self.stage / path) for path in export.RUNTIME}
        self.game_hash = runtime["TrainzLab.dll"]
        manifest = dict(compiledCandidate="r98-479", version=export.VERSION, build=98, assetRoot="TrainzResources",
                        gameSha256=self.game_hash, desktopRuntimeSha256=runtime)
        self.json(self.stage / "package-manifest.json", manifest)
        self.json(self.stage.with_suffix(".json"), manifest)
        self.json(self.stage / "config/paths.local.json", {"assets": "../TrainzResources", "compiled_bridge": "../gameplay/bridge"})
        self.regression = self.root / "regression.json"
        summaries = []
        for group in sorted(export.GROUPS):
            result = self.make_result(group)
            summaries.append(dict(name=group, passed=True, candidateSha256=self.game_hash,
                                  result=str(result), checks=1, failed=[]))
            self.guard(f"build97f10-{group}")
        self.json(self.regression, summaries)

        metadata = self.candidate / "content-metadata"
        contents = {
            "assets/manifest.json": b"trainz resources",
            "gameplay/bridge/profile.dat": b"route-only session",
            "ui/dialog.png": b"interface",
        }
        rows = []
        for logical, data in contents.items():
            rel = logical.replace("assets/", "TrainzResources/", 1) if logical.startswith("assets/") else logical
            actual = self.stage / rel
            self.put(actual, data)
            rows.append(dict(Path=logical, Bytes=len(data), Sha256=export.file_hash(actual)))
        self.put(self.previous / "assets/manifest.json", contents["assets/manifest.json"])
        self.json(metadata / "content-index.json", dict(AssetRoot="assets", Files=rows))
        index_hash = export.file_hash(metadata / "content-index.json")
        self.json(metadata / "content-package-map.json", dict(ContentIndexSha256=index_hash, Files=[
            dict(row, Blob="content-blobs/" + row["Sha256"]) for row in rows]))
        package_map_hash = export.file_hash(metadata / "content-package-map.json")
        self.json(metadata / "android-bootstrap.json", dict(ContentSha256=index_hash, PackageMapSha256=package_map_hash,
                                                                  MaximumContentBytes=sum(map(len, contents.values()))))
        source_file = self.candidate / "source-manifest.json"
        self.json(source_file, dict(desktopDllSha256=self.game_hash, versionName=export.VERSION, versionCode=export.VERSION_CODE,
                                    sources=[{}], desktopProject=str(self.stage.with_name("desktop-r98-479") / "Game93.csproj")))
        self.json(self.candidate / "shared-content-readback.json", dict(windowsDllSha256=self.game_hash, desktopOnly=[],
                  sourceManifestSha256=export.file_hash(source_file), contentIndexSha256=index_hash,
                  packageMapSha256=package_map_hash, sharedContentFiles=3, checkedBlobs=3, createSessionFiles=1, checkedSources=1))
        shell_project = self.candidate / "files/src/Game/Android/ShellApp/TrainzLab.Android.Shell.csproj"
        self.build_guard = self.guard("build93-apk-candidate-r98-479-test-build-package", [
            str(shell_project), "-t:Package", "-p:TrainsLabAndroidSourceManifestSha256=" + export.file_hash(source_file)])
        self.signed.mkdir()
        with zipfile.ZipFile(self.apk, "w") as package:
            for name in export.METADATA:
                package.write(metadata / name, arcname="assets/" + name)
            for row in rows:
                package.writestr("assets/content-blobs/" + row["Sha256"], contents[row["Path"]])
            package.writestr("assemblies/TrainzLab.dll", b"android managed game")
            package.writestr("assemblies/TrainzLab.Android.Shell.dll", b"android managed shell")
            package.writestr("lib/arm64-v8a/libaot-TrainzLab.dll.so", b"android native game AOT")
        self.apk_hash = export.file_hash(self.apk)
        self.android_receipt = self.candidate / "readback-r1/result.json"
        binary = self.android_receipt.with_name("TrainzLab.dll")
        self.put(binary, b"android managed game")
        self.embedded_report = self.make_result("r98-479-test-embedded", self.root / "artifacts/build97-fix10-20261123/runs")
        self.json(self.embedded_report, dict(export.read(self.embedded_report), inspectedDllSha256=export.file_hash(binary)))
        self.json(self.signed / "candidate-only.json", dict(signedApk=str(self.apk), versionName=export.VERSION,
                  versionCode=export.VERSION_CODE, sameSigningInputs=True, apkBytes=self.apk.stat().st_size))
        self.json(self.android_receipt, dict(passed=True, sameSigner=True, surveyorBinaryInspectionPending=False,
                  versionName=export.VERSION, versionCode=export.VERSION_CODE, apkSha256=self.apk_hash, logicalFiles=3,
                  uniqueVerifiedBlobs=3, surveyorBinaryReport=str(self.embedded_report),
                  gameDllSha256=export.file_hash(binary)))
        self.json(self.handset, dict(passed=True, apkSha256=self.apk_hash))

    def put(self, path, data):
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data)

    def json(self, path, value):
        path.parent.mkdir(parents=True, exist_ok=True)
        if path.exists():
            path.unlink()
        export.write(path, value)

    def guard(self, tag, command=()):
        path = self.guard_root / tag / "guard.json"
        self.json(path, dict(passed=True, exit=0, command=list(command)))
        return path

    def make_result(self, tag, runs=None):
        result = (runs or self.root / "runs") / tag / "result.json"
        self.json(result, dict(passed=True, checks=[dict(ok=True)]))
        self.json(result.with_name("execution.json"), dict(exit=0, candidate=str(self.stage),
                  assemblies={"TrainzLab.dll": self.game_hash}))
        return result

    def preflight(self, with_handset=False):
        return export.preflight(self.root, self.stage, self.candidate, "r98-479", self.regression,
                                handset=self.handset if with_handset else None)

    def check_unpublished(self):
        self.assertFalse(any(path.exists() for path in (self.release, self.appload, self.delivery)))
        self.assertFalse(list(self.stage.parent.glob(".build-98-*")))

    def test_complete_preflight_is_read_only_and_publish_reuses_links(self):
        receipt, files, apk, manifest = self.preflight(with_handset=True)
        self.check_unpublished()
        self.assertEqual(sum(receipt["windows"]["regressionChecks"].values()), 15)
        self.assertEqual(receipt["android"]["sharedFiles"], 3)
        with patch.object(export, "smoke_exe", return_value={"windowTitle": "Trainz 0.9.8 (build 98)"}) as smoke:
            result = export.publish(self.root, self.stage, receipt, files, apk, manifest)
        self.assertEqual(result, self.delivery / "result.json")
        self.assertEqual(smoke.call_count, 1)
        self.assertTrue(os.path.samefile(self.release / "TrainzResources/manifest.json", self.previous / "assets/manifest.json"))
        self.assertTrue(os.path.samefile(self.release / "TrainzLab.exe", self.stage / "TrainzLab.exe"))
        self.assertTrue(os.path.samefile(self.appload / "prelauch.apk", self.apk))
        self.assertEqual(export.read(result)["android"]["path"], str(self.appload / "prelauch.apk"))
        self.assertFalse((self.release / "assets").exists())
        self.assertTrue(export.read(self.release / "package-manifest.json")["releaseExported"])
        self.assertFalse(export.read(self.stage / "package-manifest.json").get("releaseExported", False))

    def test_publish_requires_handset_or_explicit_offline_approval(self):
        receipt, files, apk, manifest = self.preflight()
        with self.assertRaisesRegex(ValueError, "handset evidence"):
            export.publish(self.root, self.stage, receipt, files, apk, manifest)
        self.check_unpublished()

    def test_failure_during_second_publish_rolls_back_first(self):
        receipt, files, apk, manifest = self.preflight(with_handset=True)
        rename = Path.rename

        def fail_second(source, target):
            if target == self.appload:
                raise PermissionError("synthetic publish failure")
            return rename(source, target)

        with patch.object(export, "smoke_exe", return_value={"windowTitle": "Trainz 0.9.8 (build 98)"}), \
                patch.object(Path, "rename", fail_second), self.assertRaises(PermissionError):
            export.publish(self.root, self.stage, receipt, files, apk, manifest)
        self.check_unpublished()
        self.assertEqual(export.file_hash(self.apk), self.apk_hash)

    def test_smoke_failure_never_publishes_either_package(self):
        receipt, files, apk, manifest = self.preflight(with_handset=True)
        with patch.object(export, "smoke_exe", side_effect=ValueError("synthetic startup failure")), self.assertRaises(ValueError):
            export.publish(self.root, self.stage, receipt, files, apk, manifest)
        self.check_unpublished()

    def test_old_regression_rejected(self):
        rows = export.read(self.regression)
        rows[0]["candidateSha256"] = "r478"
        self.json(self.regression, rows)
        with self.assertRaisesRegex(ValueError, "Regression group"):
            self.preflight()

    def test_changed_signed_bytes_rejected(self):
        with self.apk.open("ab") as stream:
            stream.write(b"changed")
        info = export.read(self.signed / "candidate-only.json")
        self.json(self.signed / "candidate-only.json", dict(info, apkBytes=self.apk.stat().st_size))
        with self.assertRaisesRegex(ValueError, "APK hash"):
            self.preflight()

    def test_changed_windows_shared_file_rejected(self):
        self.put(self.stage / "ui/dialog.png", b"wrong")
        with self.assertRaisesRegex(ValueError, "content differs: ui/dialog.png"):
            self.preflight()

    def test_private_playtest_receipt_excludes_a_mixed_stage(self):
        self.json(self.stage / "local-playtest-receipt.json",
                  {"schema": "trainzlab-classic-playtest-stage/1", "releaseEligible": False})
        with self.assertRaisesRegex(ValueError, "local playtest"):
            self.preflight()
        self.check_unpublished()

    def test_installed_user_route_view_excluded_from_stock_inventory(self):
        self.put(self.stage / "TrainzResources/maps/my-yard/prepared-runtime-origin98.json", b"a" * 64)
        with self.assertRaisesRegex(ValueError, "installed user route"):
            export.inventory(self.stage)

    def test_unreferenced_blob_in_matched_apk_rejected(self):
        # Simulate a packer including an old blob before signing and recording its final digest.
        with zipfile.ZipFile(self.apk, "a") as package:
            package.writestr("assets/content-blobs/" + "0" * 64, b"leftover fixture")
        info = export.read(self.signed / "candidate-only.json")
        self.json(self.signed / "candidate-only.json", dict(info, apkBytes=self.apk.stat().st_size))
        self.json(self.android_receipt, dict(export.read(self.android_receipt), apkSha256=export.file_hash(self.apk)))
        with self.assertRaisesRegex(ValueError, "content blob inventory"):
            self.preflight()
        self.check_unpublished()

    def test_distinct_blob_count_and_size_with_shared_logical_entries(self):
        digest = "a" * 64
        rows = {name: {"Sha256": digest, "Bytes": 4} for name in ("first", "second")}
        for contents in (None, b"x", b"data"):
            with self.subTest(contents=contents), zipfile.ZipFile(BytesIO(), "w") as package:
                if contents is not None:
                    package.writestr("assets/content-blobs/" + digest, contents)
                if contents == b"data":
                    export.verify_blob_inventory(package, rows)
                else:
                    with self.assertRaisesRegex(ValueError, "content blob inventory"):
                        export.verify_blob_inventory(package, rows)

    def test_different_handset_apk_rejected(self):
        self.json(self.handset, dict(passed=True, apkSha256="unrelated"))
        with self.assertRaisesRegex(ValueError, "Handset evidence"):
            self.preflight(with_handset=True)

    def test_wrong_compiled_android_sources_rejected(self):
        guard = export.read(self.build_guard)
        guard["command"][-1] = "-p:TrainsLabAndroidSourceManifestSha256=unrelated"
        self.json(self.build_guard, guard)
        with self.assertRaisesRegex(ValueError, "package build guard"):
            self.preflight()

    def test_stale_embedded_report_rejected_after_android_binary_changes(self):
        changed_game = b"android rebuilt game"
        with zipfile.ZipFile(self.apk) as package:
            members = {member: package.read(member) for member in package.namelist()}
        members["assemblies/TrainzLab.dll"] = changed_game
        with zipfile.ZipFile(self.apk, "w") as package:
            for member, data in members.items():
                package.writestr(member, data)
        binary = self.android_receipt.with_name("TrainzLab.dll")
        self.put(binary, changed_game)
        signed_receipt = self.signed / "candidate-only.json"
        self.json(signed_receipt, dict(export.read(signed_receipt), apkBytes=self.apk.stat().st_size))
        self.json(self.android_receipt, dict(export.read(self.android_receipt), apkSha256=export.file_hash(self.apk),
                                            gameDllSha256=export.file_hash(binary)))
        with self.assertRaisesRegex(ValueError, "Android embedded inspection DLL hash"):
            self.preflight()
        self.check_unpublished()

    def test_legacy_embedded_report_without_dll_pin_rejected(self):
        report = export.read(self.embedded_report)
        del report["inspectedDllSha256"]
        self.json(self.embedded_report, report)
        with self.assertRaisesRegex(ValueError, "Android embedded inspection DLL hash"):
            self.preflight()
        self.check_unpublished()


if __name__ == "__main__":
    main()
