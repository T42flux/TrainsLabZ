"""Exercise the generated Android folder result handler with a hosted document provider."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
from time import monotonic

from check_classic_raw_route_transports98 import HERE, PROGRAM, run
from probe_android_classic_general_cdp98 import extract


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for field in ("runtime", "activity", "stock", "raw_fixture", "prepared_folder", "output", "state"):
        parser.add_argument(field, type=Path)
    parser.add_argument("--junction-source", type=Path)
    parser.add_argument("--cold-timeout-seconds", type=int, default=360,
                        help="Maximum time for the separate cold startup process (default: 360 seconds).")
    args = parser.parse_args()
    if args.cold_timeout_seconds <= 0:
        parser.error("--cold-timeout-seconds must be positive")
    args.output.mkdir()
    args.state.mkdir()
    activity = args.activity.read_text(encoding="utf-8-sig")
    entry = extract(activity, "    private const int LocalKuidFolderRequest98", "    private void CopyPreparedKuidFolder98(")
    result = extract(activity, "    protected override void OnActivityResult(", "        if (requestCode != FatalLogRequest98")
    readers = extract(activity, "    private void CopyPreparedKuidFolder98(", "    private void ShowLocalKuidPickerFailure98(")
    assert activity.count("CopyLocalKuidDocument98(") == 1
    assert activity.count("state?.GetBoolean(LocalKuidFolderState98)") == 1
    assert activity.count("outState.PutBoolean(LocalKuidFolderState98, _localKuidFolderPending98)") == 1
    assert activity.count("PickLocalKuidPackage98=()=>RunOnUiThread(OpenLocalKuidPicker98)") == 1
    assert 'Intent.ActionOpenDocument)' not in activity and "OpenLocalKuidSource98" not in activity
    existing = (HERE / "Build98AndroidClassicSafProbe.cs").read_text(encoding="utf-8-sig")
    provider = existing[existing.index("    private sealed record AppDirectory"):]
    provider = provider.replace("private sealed record AppDirectory", "internal sealed record AppDirectory", 1)
    provider = provider.replace("private sealed class PickerActivity(string state)", "internal sealed partial class PickerActivity(string state) : ActivityStub", 1)
    provider = provider.replace("internal sealed class Uri(string id, bool children = false)",
                               'internal sealed class Uri(string id, bool children = false, bool tree = true, string scheme = "content")', 1)
    provider = provider.replace('internal string Scheme => "content";', 'internal string Scheme => scheme;\n        internal bool Tree => tree;', 1)
    provider = provider.replace("        internal static string GetTreeDocumentId(Uri uri)",
                               "        internal static bool IsTreeUri(Uri uri) => uri.Tree;\n        internal static string GetTreeDocumentId(Uri uri)", 1)
    provider = provider.replace("        // GENERATED_SAF_METHODS", entry + result + "    }\n\n" + readers, 1)
    generated = args.output / "Picker.generated.cs"
    namespaces = ("System", "System.Collections.Generic", "System.Linq", "System.IO", "System.Threading",
                  "System.Threading.Tasks", "Android.Content")
    generated.write_text("\n".join(f"global using {name};" for name in namespaces) +
                         "\ninternal static partial class FolderOnlySaf\n{\n" + provider, encoding="utf-8")
    runner = args.output / "probe.dll"
    dotnet = PROGRAM / "dotnet.exe"
    compiler = PROGRAM / "sdk/8.0.412/Roslyn/bincore/csc.dll"
    refs = sorted((PROGRAM / "packs/Microsoft.NETCore.App.Ref/8.0.18/ref/net8.0").glob("*.dll"))
    refs.append(args.runtime / "TrainzLab.dll")
    started = monotonic()
    run([dotnet, compiler, "-nologo", "-noconfig", "-target:exe", "-langversion:12.0", "-nullable:enable",
         f"-out:{runner}", *(f"-reference:{ref}" for ref in refs), generated,
         HERE / "Build98AndroidFolderOnlyPickerProbe.cs"], args.output / "compile.log", 45)
    phase_seconds = {"compile": round(monotonic() - started, 3)}
    for phase in ("picker", "cold"):
        inputs = [args.output, args.state]
        if args.junction_source is not None:
            inputs.append(args.junction_source)
        started = monotonic()
        run([dotnet, "exec", "--runtimeconfig", args.runtime / "TrainzLab.runtimeconfig.json", "--depsfile",
             args.runtime / "TrainzLab.deps.json", runner, phase, args.stock, args.raw_fixture, args.prepared_folder,
             *inputs], args.output / f"{phase}.log", args.cold_timeout_seconds if phase == "cold" else 120)
        phase_seconds[phase] = round(monotonic() - started, 3)
    picker = (args.output / "picker.json").read_bytes()
    cold = (args.output / "cold.json").read_bytes()
    (args.output / "binding.json").write_text(json.dumps(dict(
        activity=str(args.activity.resolve()), activitySha256=sha256(args.activity.read_bytes()).hexdigest(),
        desktopDllSha256=sha256((args.runtime / "TrainzLab.dll").read_bytes()).hexdigest(),
        rawFixtureSha256=sha256((args.raw_fixture / "fixture.json").read_bytes()).hexdigest(),
        preparedKuidSha256=sha256((args.prepared_folder / "package.json").read_bytes()).hexdigest(),
        junctionSource=str(args.junction_source.resolve()) if args.junction_source is not None else None,
        pickerSha256=sha256(picker).hexdigest(), coldSha256=sha256(cold).hexdigest(),
        coldTimeoutSeconds=args.cold_timeout_seconds, phaseSeconds=phase_seconds,
        pickerProcess=json.loads(picker)["process"], coldProcess=json.loads(cold)["process"]),
        indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
