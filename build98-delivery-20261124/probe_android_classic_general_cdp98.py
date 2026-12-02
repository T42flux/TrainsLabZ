"""Replay real Classic CDP documents through a pinned Android Activity on a desktop host."""

import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess


HERE = Path(__file__).resolve().parent
ACTIVITY_TARGET = "Android/ShellApp/AndroidShellActivity.cs"


def sha(path):
    with path.open("rb") as source:
        result = hashlib.sha256()
        for block in iter(lambda: source.read(1024 * 1024), b""):
            result.update(block)
        return result.hexdigest()


def extract(text, begin, end):
    if text.count(begin) != 1 or text.count(end) != 1 or text.index(begin) >= text.index(end):
        raise ValueError(f"Source boundaries differ for {begin!r}")
    return text[text.index(begin):text.index(end)]


def load(path):
    return path.read_text(encoding="utf-8-sig")


def one_replace(text, marker, block):
    if text.count(marker) != 1:
        raise ValueError(f"Missing or repeated marker {marker!r}")
    return text.replace(marker, block)


def run(command, log, env, timeout):
    with log.open("wb") as dest:
        result = subprocess.run(command, stdout=dest, stderr=subprocess.STDOUT, env=env, timeout=timeout)
    print(f"{log}: exit {result.returncode}")
    if result.returncode:
        print("\n".join(log.read_text(encoding="utf-8", errors="replace").splitlines()[-20:]))
    return result.returncode


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("prepared", type=Path, help="Host Android recipe output containing source-manifest.json")
    parser.add_argument("runtime", type=Path, help="Pinned desktop managed assembly directory")
    parser.add_argument("stock", type=Path, help="Inherited staged TrainzResources")
    parser.add_argument("audit", type=Path, help="Original Classic privileges audit")
    parser.add_argument("gas_station", type=Path, help="Exact authorized original gas station CDP")
    parser.add_argument("output", type=Path, help="Fresh output and private state directory")
    parser.add_argument("--carz-gate", choices=("smoke-start", "other-attachment", "standalone-mesh"), default="smoke-start",
                        help="Expected refusal for the full multi-owner Carz archive")
    opts = parser.parse_args()
    prepared, runtime, stock, audit, gas = (source.resolve(strict=True) for source in
                                            (opts.prepared, opts.runtime, opts.stock, opts.audit, opts.gas_station))
    manifest_path = prepared / "source-manifest.json"
    manifest = json.loads(load(manifest_path))
    receipt = json.loads(load(prepared / "prepare-receipt.json"))
    if receipt["sourceManifestSha256"] != sha(manifest_path):
        raise ValueError("Host preparation manifest SHA differs")
    activity = prepared / "files/src/Game" / ACTIVITY_TARGET
    (activity_row,) = (row for row in manifest["sources"] if row["target"] == ACTIVITY_TARGET)
    dll_sha, activity_sha = sha(runtime / "TrainzLab.dll"), sha(activity)
    if dll_sha != manifest["desktopDllSha256"] or activity_sha != activity_row["sha256"]:
        raise ValueError("Activity or desktop DLL differs from the sealed Android recipe input")
    activity_text = load(activity)
    dispatch = extract(activity_text, "    private void CopyPreparedKuidFolder98(", "    private void ShowLocalKuidPickerFailure98(").rstrip()
    if dispatch.count("ClassicSourceImports98.TryQueue(") != 1 or dispatch.count("ClassicSourceImports98.QueueFolder(") != 1:
        raise ValueError("Generated Activity is missing unified Classic picker dispatch")
    if activity_text.count("AssetLoader.ApplyAndroidLocalContentAtStartup98(runtimeAssets, userData)") != 1:
        raise ValueError("Generated Activity is missing normal local startup dispatch")

    saf = HERE / "Build98AndroidClassicSafProbe.cs"
    rights = HERE / "Build98ClassicPrivilegesProbe.cs"
    fixture = HERE / "Build98AndroidClassicGeneralCdpProbe.cs"
    saf_text = load(saf)
    adapter = one_replace(extract(saf_text, "    private sealed record AppDirectory(", "\n}\n\nnamespace Android.Net"),
                          "        // GENERATED_SAF_METHODS", dispatch)
    provider = saf_text[saf_text.index("namespace Android.Net"):]
    rights_text = load(rights)
    rights_methods = extract(rights_text, "static byte[] Owner(", "static bool MentionsRights(")
    rights_frame = rights_text[rights_text.index("readonly ref struct PrivilegeProbeFrame"):]
    probe = one_replace(load(fixture), "    // GENERATED_PRIVILEGE_READER", rights_methods)
    probe = one_replace(probe, "    // GENERATED_PROVIDER_ADAPTER", adapter) + "\n" + provider + "\n" + rights_frame

    output = opts.output.resolve()
    output.mkdir(parents=True)
    generated = output / "Build98AndroidClassicGeneralCdpProbe.generated.cs"
    generated.write_text(probe, encoding="utf-8", newline="\n")
    pins = {"generatedActivity": str(activity), "generatedActivitySha256": activity_sha,
            "dispatchSha256": hashlib.sha256(dispatch.encode()).hexdigest(), "desktopDllSha256": dll_sha,
            "desktopRuntime": str(runtime), "stock": str(stock), "prepareManifestSha256": sha(manifest_path),
            "auditSha256": sha(audit), "gasStationCdpSha256": sha(gas), "probeSha256": sha(fixture),
            "providerAdapterSha256": sha(saf), "privilegeReaderSha256": sha(rights), "generatedProbeSha256": sha(generated),
            "expectedCarzArchiveGate": opts.carz_gate}
    (output / "pins.json").write_text(json.dumps(pins, indent=2) + "\n", encoding="utf-8")

    root = Path(os.environ["ProgramFiles"]) / "dotnet"
    dotnet = root / "dotnet.exe"
    compiler = root / "sdk/8.0.412/Roslyn/bincore/csc.dll"
    ref = root / "packs/Microsoft.NETCore.App.Ref/8.0.18/ref/net8.0"
    runner = output / "android-classic-cdp-probe.dll"
    env = dict(os.environ, BUILD93_PAYLOAD=str(stock.parent), ALSOFT_DRIVERS="null")
    env["PATH"] = str(stock.parent / "runtimes/win-x64/native") + os.pathsep + env["PATH"]
    compile_args = [dotnet, compiler, "-nologo", "-noconfig", "-target:exe", "-langversion:12.0", "-nullable:enable", f"-out:{runner}"]
    for reference in sorted(ref.glob("*.dll")) + [runtime / "TrainzLab.dll"]:
        compile_args.append(f"-reference:{reference}")
    if run([*compile_args, generated], output / "compile.log", env, 45):
        return 1
    command = [dotnet, "exec", "--runtimeconfig", runtime / "TrainzLab.runtimeconfig.json",
               "--depsfile", runtime / "TrainzLab.deps.json", runner, stock, audit, gas, output, opts.carz_gate]
    if run(command, output / "run.log", env, 60):
        return 1
    if run([*command, "--cold"], output / "cold.log", env, 45):
        return 1
    for name in ("result.json", "cold-result.json"):
        if json.loads(load(output / name))["gameAssemblySha256"] != dll_sha:
            raise ValueError(f"The offline replay loaded a different managed game assembly in {name}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
