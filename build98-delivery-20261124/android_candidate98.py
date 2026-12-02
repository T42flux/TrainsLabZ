"""Use the signed Android pipeline with Build 98's version, source, and signer."""
import hashlib
import json
from pathlib import Path
import sys

desktop, tag = sys.argv[1:3]
options = sys.argv[3:]
assert options in ([], ["--resume-package"]), options
resume_package = bool(options)
assert desktop.startswith("r98-")
here = Path(__file__).absolute().parent
recipe = here.parent / "fix11-delivery-20261123/android_candidate.py"
source = recipe.read_text(encoding="utf-8-sig")
probe_source = (here.parent / "fix10-delivery-20261123/AndroidSurveyor.cs").read_text(encoding="utf-8-sig")
for old, new in (
    ("        using var pe = new PEReader(stream);", """        string inspectedDllSha256 = Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(stream)).ToLowerInvariant();
        stream.Position = 0;
        using var pe = new PEReader(stream);"""),
    ("JsonSerializer.Serialize(new { passed, checks })",
     "JsonSerializer.Serialize(new { passed, checks, inspectedDllSha256 })"),
):
    assert probe_source.count(old) == 1, old
    probe_source = probe_source.replace(old, new)
probe_source = probe_source.replace("using System.Reflection.Metadata;", "using System.Reflection.Metadata;\nusing System.Reflection.Metadata.Ecma335;")
probe_source = probe_source.replace('"SaveSurveyorCopy90"', '"SaveSurveyorCopy98", "DrawSurveyorAnalog98", "DrawRuleDocument98"')
probe_source = probe_source.replace("        var embedded =", """        var saveHandles = window.GetMethods().Where(handle =>
            metadata.GetString(metadata.GetMethodDefinition(handle).Name) == "SaveSurveyorCopy98").ToArray();
        var wrapper = methods.Single(m => metadata.GetString(m.Name) == "SaveSurveyorCopy90");
        var wrapperIl = pe.GetMethodBody(wrapper.RelativeVirtualAddress).GetILBytes()!;
        Check("SaveSurveyorCopy90 forwards to the Build 98 implementation", saveHandles.Length == 1 &&
            wrapperIl.Length == 8 && wrapperIl[0] == 0x02 && wrapperIl[1] == 0x28 &&
            BitConverter.ToInt32(wrapperIl, 2) == MetadataTokens.GetToken(saveHandles[0]) &&
            wrapperIl[6] == 0x26 && wrapperIl[7] == 0x2a);
        var editor = metadata.TypeDefinitions.Select(metadata.GetTypeDefinition)
            .Single(t => metadata.GetString(t.Namespace) == "TrainzLab.Engine.Surveyor.EditorIntegration" &&
                metadata.GetString(t.Name) == "SurveyorEditorSession");
        Check("Build 98 spline insertion is included", editor.GetMethods().Select(metadata.GetMethodDefinition)
            .Any(m => metadata.GetString(m.Name) == "TryInsertSpline98" && m.RelativeVirtualAddress != 0 &&
                pe.GetMethodBody(m.RelativeVirtualAddress).GetILBytes()!.Length > 8));
        var embedded =""")
probe = here / (sys.argv[2] + "-embedded.cs")
if resume_package:
    validation = here.parent / "TrainsLabZ/artifacts/build93-validation-20261109"
    prepared = validation / ("apk-candidate-" + tag)
    stage = validation / ("stage-" + desktop)
    def read_json(path):
        return json.loads(path.read_text(encoding="utf-8-sig"))

    source_manifest = prepared / "source-manifest.json"
    shared = read_json(prepared / "shared-content-readback.json")
    stage_manifest = read_json(stage / "package-manifest.json")
    game_hash = hashlib.sha256((stage / "TrainzLab.dll").read_bytes()).hexdigest()
    assert stage_manifest["compiledCandidate"] == desktop
    assert shared["windowsDllSha256"] == stage_manifest["gameSha256"] == game_hash
    assert read_json(source_manifest)["desktopDllSha256"] == game_hash
    assert shared["sourceManifestSha256"] == hashlib.sha256(source_manifest.read_bytes()).hexdigest()
    for name in ("restore-restore.guard.log", "source-first.guard.log"):
        assert read_json(prepared / name)["passed"], name
    assert all(not (prepared / name).exists() for name in ("signed-r1", "readback-r1"))
    assert probe.read_text(encoding="utf-8") == probe_source
else:
    with probe.open("x", encoding="utf-8") as stream:
        stream.write(probe_source)
for old, new in (
    ("fix12 = desktop.startswith('r97f12-')", "fix12 = desktop.startswith('r98-')"),
    ("version = 9712 if fix12 else 9711", "version = 9800"),
    ("fix_name = '97-fix12' if fix12 else '97-fix11'", "fix_name = '98'"),
    ("version_name = '0.9.7-fix12' if fix12 else '0.9.7-fix11'", "version_name = '0.9.8'"),
    ("signer = 'build-97-fix11-v2' if fix12 else 'build-97-fix10'", "signer = 'build-97-fix13'"),
    ("run(here/'prepare_android.py',tag,desktop)",
     """run(here.parent/'build98-delivery-20261124/prepare_android98.py',tag,desktop)
run(here.parent/'build98-delivery-20261124/readback_android_fresh_session98.py',
    candidate,candidate/'shared-content-readback.json','--stage',validation/f'stage-{desktop}')"""),
    ("probe = here.parent/'fix10-delivery-20261123/AndroidSurveyor.cs'", f"probe = Path({str(probe)!r})"),
    ("'FIX10_RESOURCE_DIR='+str(root/'src/Game/Build97F10/res')",
     "'FIX10_RESOURCE_DIR='+str(validation/f'desktop-{desktop}'/'files/res97f10')"),
    ("assert json.loads(report.read_text(encoding='utf-8'))['passed']",
     """inspection = json.loads(report.read_text(encoding='utf-8'))
assert inspection['passed'] and inspection['inspectedDllSha256'] == receipt['gameDllSha256']"""),
    ("run(android_tools/'build_apk97f9.py',tag,'-restore','restore-only','--no-free-memory-floor')",
     """if tag.endswith(('-arm64-jit','-arm64-interp','-arm64-aot-eager','-arm64-aot-java-egl')):
    assert not emulator_x64
    if tag.endswith('-arm64-aot-java-egl'):
        props = candidate/'files/src/Game/Android/GameShell/AndroidAdapterFiles.props'
        source_props = props.read_text(encoding='utf-8-sig')
        selector = ';TRAINZLAB_NATIVE_EGL_SELECTORS137'
        assert source_props.count(selector) == 1
        props.write_text(source_props.replace(selector, ''), encoding='utf-8')
    build_args = candidate/'build-args.json'
    commands = json.loads(build_args.read_text(encoding='utf-8'))
    for command in commands.values():
        if tag.endswith(('-arm64-aot-eager','-arm64-aot-java-egl')):
            command.append('-p:AndroidAotEnableLazyLoad=false')
        else:
            command[command.index('-p:RunAOTCompilation=true')] = '-p:RunAOTCompilation=false'
            if tag.endswith('-arm64-interp'):
                command[command.index('-p:UseInterpreter=false')] = '-p:UseInterpreter=true'
                command[command.index('-p:AndroidUseInterpreter=false')] = '-p:AndroidUseInterpreter=true'
    build_args.write_text(json.dumps(commands,indent=2)+'\\n',encoding='utf-8')
run(android_tools/'build_apk97f9.py',tag,'-restore','restore-only','--no-free-memory-floor')"""),
):
    assert source.count(old) == 1, old
    source = source.replace(old, new)
if resume_package:
    first = source.index("run(here.parent/'build98-delivery-20261124/prepare_android98.py'")
    package = source.index("run(android_tools/'build_apk97f9.py',tag,'-package'")
    source = source[:first] + "assert not emulator_x64\n" + source[package:]
exec(compile(source, str(recipe), "exec"), {"__file__": str(recipe)})
