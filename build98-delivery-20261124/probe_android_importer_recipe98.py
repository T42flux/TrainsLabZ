"""Generate the actual Android recipe with inherited resources and a fresh small output."""

from hashlib import sha256
import json
import os
from pathlib import Path
import runpy
import subprocess
import sys


def compile_managed(candidate, resume_activity=False, retry=False):
    commands = json.loads((candidate / "build-args.json").read_bytes())
    owner = candidate / "files/src/Game/Android"
    shell = str(owner / "ShellApp/TrainzLab.Android.Shell.csproj")
    source = str(owner / "GameShell/TrainzLab.Android.Source.csproj")
    work = candidate / ("managed-check-retry" if retry else "managed-check")
    if not resume_activity:
        work.mkdir()
    env = os.environ.copy()
    env.update(DOTNET_gcServer="0", DOTNET_CLI_TELEMETRY_OPTOUT="1",
               DOTNET_CLI_HOME=str(work), NUGET_PACKAGES=str(work / "packages"))

    def patch(command):
        settings = {"-p:RunAOTCompilation=true": "-p:RunAOTCompilation=false",
                    "-p:UseInterpreter=false": "-p:UseInterpreter=true",
                    "-p:AndroidUseInterpreter=false": "-p:AndroidUseInterpreter=true"}
        return [f"-p:TrainsLabAndroidBuildRoot={work / 'build'}" if arg.startswith("-p:TrainsLabAndroidBuildRoot=")
                else settings.get(arg, arg) for arg in command]

    build = patch(commands["build"])
    assert build.count("-t:Package") == 1 and build.count(shell) == 1
    plan = [
        ("restore", patch(commands["restore"]), 90),
        ("shared", [source if arg == shell else "-t:Build" if arg == "-t:Package" else arg for arg in build], 300 if retry else 120),
        ("activity", ["-t:Compile" if arg == "-t:Package" else arg for arg in build], 90),
    ]
    result = {}
    receipt = work / "result.json"
    if resume_activity:
        result = json.loads(receipt.read_bytes())
        assert result["restore"] == result["shared"] == 0 and result["activity"] != 0
        plan = plan[-1:]
        receipt = work / "result-activity-retry.json"
    for phase, command, timeout in plan:
        name = phase + ("-retry" if resume_activity else "") + ".log"
        with (work / name).open("x", encoding="utf-8") as log:
            try:
                status = subprocess.run(command, cwd=candidate, env=env, stdout=log, stderr=log, timeout=timeout).returncode
            except subprocess.TimeoutExpired:
                print(f"Timed out after {timeout} seconds during {phase}.", file=log)
                status = 124
        result[phase] = status
        if list(work.rglob("*.apk")):
            raise RuntimeError("The offline check must not package an APK.")
        receipt.write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
        print(f"{phase}: {status}", flush=True)
        if status:
            break
    return next((status for status in result.values() if status != 0), 0)


def main():
    if sys.argv[1] in {"--compile-managed", "--compile-activity", "--retry-managed"}:
        raise SystemExit(compile_managed(Path(sys.argv[2]).resolve(), resume_activity=sys.argv[1] == "--compile-activity",
                                         retry=sys.argv[1] == "--retry-managed"))
    revision, inherited, output = sys.argv[1:4]
    overlays = sys.argv[4:]
    recipes = {
        "--partitioned-profile-source-check": ["partitioned_native_profile_app_intake98.py"],
        "--partitioned-profile-controls-check": ["partitioned_native_profile_capture_aliases_r61398.py",
                                                 "partitioned_profile_import_controls_r61598.py"],
        "--prepared-runtime-scene-check": ["prepared_runtime_scene_import98.py"],
    }
    if len(overlays) > 1 or overlays and overlays[0] not in recipes:
        raise ValueError("Expected one known optional source overlay check.")
    delivery = Path(__file__).resolve().parent
    out = Path(output).resolve()
    if out.exists():
        raise FileExistsError(out)
    validation = delivery.parent / "TrainsLabZ/artifacts/build93-validation-20261109"
    binary = validation / f"desktop-{revision}/bin/Release/net8.0/TrainzLab.dll"
    payload = validation / f"stage-{inherited}"
    if not binary.is_file() or not (payload / "package-manifest.json").is_file():
        raise ValueError("Supply a compiled revision and its retained resource stage.")

    read_text = Path.read_text
    manifest_path = validation / f"desktop-{revision}/sources.json"
    source_overlay = None
    if overlays:
        sources = json.loads(manifest_path.read_bytes())
        rows = sources["sources"]
        changed = {}

        def edit(name, old, new):
            row, = [entry for entry in rows if Path(entry["logical"]).name == name]
            source = changed[name] if name in changed else Path(row["source"]).read_text(encoding="utf-8-sig")
            assert source.count(old) == 1, name
            changed[name] = source.replace(old, new, 1)

        def add(name):
            assert all(Path(entry["logical"]).name != name for entry in rows), name
            rows.append({"logical": "src/Game/Build98/" + name})
            changed[name] = (delivery / name).read_text(encoding="utf-8-sig")

        for supplier in recipes[overlays[0]]:
            runpy.run_path(str(delivery / supplier), init_globals={"edit": edit, "add": add})
        scratch = out.with_name(out.name + "-source-overlay")
        scratch.mkdir()
        for row in rows:
            name = Path(row["logical"]).name
            if name not in changed:
                continue
            text = changed[name].encode("utf-8")
            path = scratch / name
            path.write_bytes(text)
            row.update(source=str(path), sha256=sha256(text).hexdigest())
        source_overlay = json.dumps(sources)

    def redirected(self, *args, **kwargs):
        if source_overlay is not None and self.name == "sources.json" and self.resolve() == manifest_path.resolve():
            return source_overlay
        source = read_text(self, *args, **kwargs)
        if self.name == "prepare_apk97f9.py":
            for old, new, count in (
                ("out = H/('apk-candidate-'+tag)", f"out = Path({str(out)!r})", 1),
                ("payload = H/('stage-'+desktopTag)", f"payload = Path({str(payload)!r})", 1),
                ("payload/'TrainzLab.dll'", f"Path({str(binary)!r})", 2),
            ):
                assert source.count(old) == count, old
                source = source.replace(old, new)
        return source

    recipe = delivery / "prepare_android98.py"
    sys.argv = [str(recipe), out.name, revision]
    assert "BUILD98_ANDROID_PAIRED_STAGE" not in os.environ, "Use the ordinary inherited resource stage for this check."
    Path.read_text = redirected
    try:
        runpy.run_path(str(recipe), run_name="__main__")
    finally:
        Path.read_text = read_text

    manifest = json.loads((out / "source-manifest.json").read_bytes())
    assert manifest["desktopDllSha256"] == sha256(binary.read_bytes()).hexdigest()
    if overlays == ["--prepared-runtime-scene-check"]:
        host = out / "files/src/Game/Android/ShellApp/AndroidShellActivity.cs"
        activity = host.read_text(encoding="utf-8-sig")
        assert all(activity.count(anchor) == 1 for anchor in (
            "PreparedRuntimeScenes98.TryQueueFolder(", "PreparedRuntimeScenes98.Resolve(", "AssetsDir=runtimeAssets,"))
        assert any(row["target"].endswith("/PreparedRuntimeScenes98.cs") for row in manifest["sources"])
        (out / "prepared-runtime-scene-host-overlay-check.json").write_text(json.dumps({
            "baseDesktopRevision": revision, "baseDesktopDllSha256": manifest["desktopDllSha256"],
            "sourceManifestSha256": sha256((out / "source-manifest.json").read_bytes()).hexdigest(),
            "generatedPickerSha256": sha256(host.read_bytes()).hexdigest(),
        }, indent=2) + "\n", encoding="utf-8")
    elif overlays:
        host = out / "files/src/Game/Android/ShellApp/AndroidShellActivity.cs"
        activity = host.read_text(encoding="utf-8-sig")
        assert all(activity.count(owner) == 1 for owner in (
            "PartitionedNativeProfileImports98.QueueFolder", "QueueLocalRouteFolder98(", "QueuePreparedLocalKuidFolder98("))
        assert any(row["target"].endswith("PartitionedNativeProfileImports98.cs") for row in manifest["sources"])
        archives = overlays == ["--partitioned-profile-controls-check"]
        if archives:
            assert activity.count("PartitionedNativeProfileImports98.TryQueueArchive(") == 1
            assert "Asset package (.tlkuid) or profile ZIP" in activity
        (out / "partitioned-profile-host-overlay-check.json").write_text(json.dumps({
            "baseDesktopRevision": revision, "baseDesktopDllSha256": manifest["desktopDllSha256"],
            "sourceOnlyOverlay": recipes[overlays[0]], "sourceManifestSha256": sha256((out / "source-manifest.json").read_bytes()).hexdigest(),
            "generatedPickerSha256": sha256(host.read_bytes()).hexdigest(), "markedFolderBranches": 3, "profileZipDispatch": archives,
        }, indent=2) + "\n", encoding="utf-8")
    print(f"Verified host source deployment inputs under {out}")


if __name__ == "__main__":
    main()
