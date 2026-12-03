"""Prepare the verified Build 98 Android source and content manifests."""
from hashlib import sha256
from importlib.util import module_from_spec, spec_from_file_location
from pathlib import Path
import json
import os
import sys

here = Path(__file__).absolute().parent
sys.path.insert(0,str(here))
from deployment_json98 import source_generated
from android_frame_rate98 import apply_frame_rate98
from android_host_failures98 import apply_android_host_failures98
from android_input_callback_owners98 import apply_android_input_callback_owners98
from android_surface_loss_retry98 import apply_android_surface_loss_retry98
from android_window_admission_loss98 import apply_android_window_admission_loss98
from android_inactive_key_ownership98 import apply_android_inactive_key_ownership98
from android_failed_frame_shutdown98 import apply_android_failed_frame_shutdown98
from android_ui_followup_r47098 import apply_android_ui_followup_r47098
from android_content_host_followup98 import apply_android_content_host_followup98
from android_ui_crossport_r47898 import apply_android_ui_crossport_r47898
from android_driver_handbrake_key98 import apply_android_driver_handbrake_key98
from android_fatal_screen98 import apply_android_fatal_screen98
from android_local_kuid_picker98 import apply_android_local_kuid_picker98
from android_fatal_and_picker_back98 import apply_android_fatal_and_picker_back98
from android_local_content_restart_host98 import apply_android_local_content_restart_host98
from android_prepared_kuid_folder_host98 import apply_android_prepared_kuid_folder_host98
from android_raw_classic_consist_host98 import apply_android_raw_classic_consist_host98
from android_raw_classic_ground_host98 import apply_android_raw_classic_ground_host98
from android_folder_only_import_picker98 import apply_android_folder_only_import_picker98
from android_contact_shadow98 import apply_contact_shadow_gles98
from android_blob_compaction98 import apply_android_blob_compaction98
from android_fresh_session_content98 import fresh_session_members98
from stage_baseboard_edge_textures98 import android_members as baseboard_edge_members98
from stage_inherited_candidate98 import STOCK_RUNTIME_SPLINES98, stock_runtime_spline_members98

revision = sys.argv[2].removeprefix("r98-").split("-", 1)[0] if len(sys.argv) > 2 else ""
if revision.isdecimal() and int(revision) >= 479:
    for name, expected in {"APK_VCODE": "9800", "APK_VNAME": "0.9.8", "APK_BNUM": "98"}.items():
        if os.environ.setdefault(name, expected) != expected:
            raise ValueError(f"Build 98 Android preparation requires {name}={expected}")

# Retain the compact release recipe by default. The phone generates these
# five derived packs from the same installed route data when needed.
os.environ.setdefault("FIX11_APK_DEVICE_BUILT", ",".join((
    "british-midlands-merged.bin",
    "british-midlands-path.bin",
    "british-midlands-spatial.bin",
    "rosworth-vale-sp2-path.bin",
    "rosworth-vale-sp2-spatial.bin",
)))


def apply_pinned_android_layout98(out):
    layout = here.parent / "TrainsLabZ/artifacts/build98-layout-20261128"
    pins = {
        "android_layout98.py": "23838134e63dcaa738079741b78b4a98eedf192e129a42168178cecea033a9cd",
        "sources/android/VerifiedContentDeployment.AppFolders98.cs":
            "645e5385fefbee4127e5eb9f8154b67254124e90cccfd0a2f165d604fe59b0d9",
    }
    for member, expected in pins.items():
        path = layout / member
        if sha256(path.read_bytes()).hexdigest() != expected:
            raise ValueError(f"Build 98 Android layout source differs from the layout98-r2 pin: {path}")
    spec = spec_from_file_location("build98_pinned_android_layout", layout / "android_layout98.py")
    supplier = module_from_spec(spec)
    spec.loader.exec_module(supplier)
    return supplier.apply_android_layout98(out)


def stage_asset_member(payload, logical):
    relative = Path(logical)
    if relative.parts[0] == "assets" and (payload / "TrainzResources" / "manifest.json").is_file():
        return payload.joinpath("TrainzResources", *relative.parts[1:])
    return payload / relative


def stage_asset_destination(payload, path):
    relative = path.relative_to(payload)
    if relative.parts[0] == "TrainzResources":
        relative = Path("assets", *relative.parts[1:])
    return relative.as_posix()


def verify_android_stock_runtime_splines98(payload, stage_manifest, content):
    prefix = f"assets/{STOCK_RUNTIME_SPLINES98.as_posix()}/"
    packaged = [row for row in content if row["destination"].startswith(prefix)]
    stock_bank = stage_manifest.get("stockRuntimeSplines98")
    if stock_bank is None and not packaged:
        return
    if stock_bank is None:
        raise ValueError("Android stock runtime spline package requires a staged receipt")
    stock_directory = stage_asset_member(payload, prefix.rstrip("/"))
    stock_rows = stock_runtime_spline_members98(stock_directory, stock_bank["manifestSha256"])
    if stock_rows != stock_bank["members"]:
        raise ValueError("Android stock runtime spline package differs from the staged receipt")
    expected = []
    for row in stock_rows:
        destination = f"assets/{row['path']}"
        path = stage_asset_member(payload, destination)
        expected.append(dict(file=str(path), destination=destination, sha256=row["sha256"]))
    if sorted(packaged, key=lambda row: row["destination"]) != expected:
        raise ValueError("Android stock runtime spline members differ from the content plan")


def apply_driver_text_owners98(path, desktop):
    source = path.read_text(encoding="utf-8-sig")
    before = "_driverSaveNameOpen||_driverFindOpen||SettingsEditorOwnsInput"
    after = "_driverSaveNameOpen||DriverFindVisible98||QuickDriveDateOwnsText98||SettingsEditorOwnsInput"
    owners = {
        "TrainzLabWindow.GlobalConsists89.cs": "GlobalConsistNameOwnsText98",
        "TrainzLabWindow.UserConsists89.cs": "UserConsistNameOwnsText98",
        "TrainzLabWindow.ImportedContent98.cs": "ImportedContentOwnsText98",
    }
    shared = json.loads((desktop / "sources.json").read_text(encoding="utf-8-sig"))["sources"]
    declarations = {
        Path(row["logical"]).name: Path(row["source"]).read_text(encoding="utf-8-sig")
        for row in shared if Path(row["logical"]).name in owners
    }
    for file, owner in owners.items():
        if "bool " + owner in declarations.get(file, ""):
            after += "||" + owner
    assert source.count(before) == 1, path
    path.write_text(source.replace(before, after), encoding="utf-8")


recipe = here.parent / "fix11-delivery-20261123/prepare_android.py"
text = recipe.read_text(encoding="utf-8-sig")
old = 'for directory in ("assets/prepared-geometry", "assets/effects/surveyor-environment"):'
new = '''for directory in ("assets/prepared-geometry", "assets/effects/surveyor-environment", "assets/ui/profile-rules", "assets/catalog/world-materials98", "assets/catalog/bump-materials98", "assets/prebuilt"):
    if directory in ("assets/ui/profile-rules", "assets/catalog/world-materials98", "assets/catalog/bump-materials98", "assets/prebuilt") and not (payload / directory).is_dir():
        continue'''
assert text.count(old) == 1
text = text.replace(old,new)
anchor = "content = content + fix11_content"
assert text.count(anchor) == 1
text = text.replace(anchor, '''offsets = payload / "assets/catalog/surveyor/surveyor-trackside-offsets98.json"
if not offsets.is_file():
    offsets = payload / "assets/catalog/surveyor-trackside-offsets98.json"
if offsets.is_file():
    fix11_content.append(dict(file=str(offsets), destination=offsets.relative_to(payload).as_posix(), sha256=sha(offsets)))
navigation_sound = payload / "assets/sounds/ui/navpoint-complete.wav"
if navigation_sound.is_file():
    fix11_content.append(dict(file=str(navigation_sound), destination=navigation_sound.relative_to(payload).as_posix(), sha256=sha(navigation_sound)))
for directory in ("catalog", "local/catalog", "surveyor-contexts/british-builtin/catalog"):
    destination = "assets/" + directory + "/vehicle/stock_bogie_animation98.json"
    path = stage_asset_member(payload, destination)
    if not path.is_file():
        destination = "assets/" + directory + "/stock_bogie_animation98.json"
        path = stage_asset_member(payload, destination)
    if path.is_file():
        fix11_content.append(dict(file=str(path), destination=destination, sha256=sha(path)))
destination = "assets/catalog/kin/17590b918dc05fc36aeb09091d41b824464344750297c29cba9b08bc661d42ec.kin"
path = stage_asset_member(payload, destination)
if path.is_file():
    fix11_content.append(dict(file=str(path), destination=destination, sha256=sha(path)))
for directory in ("effects", "local/effects", "surveyor-contexts/british-builtin/effects"):
    for name in ("original-steam.png", "tender-smoke98.json"):
        destination = "assets/" + directory + "/" + name
        path = stage_asset_member(payload, destination)
        if path.is_file():
            fix11_content.append(dict(file=str(path), destination=destination, sha256=sha(path)))
for name in ("exception.tga", "exception_click.tga"):
    destination = "assets/ui/native-exception/" + name
    path = stage_asset_member(payload, destination)
    if path.is_file():
        fix11_content.append(dict(file=str(path), destination=destination, sha256=sha(path)))
for directory in ("assets/catalog/surveyor-scenery98", "assets/catalog/surveyor-splines98", "assets/catalog/surveyor-stock98",
                  "assets/catalog/surveyor-rosworth-scenery98", "assets/catalog/surveyor-paint98",
                  "assets/catalog/track-objects98", "assets/catalog/track-speedboards98", "assets/catalog/track-decorations98",
                  "assets/catalog/surveyor-context-scenery98", "assets/catalog/fixed-track-marks98", "assets/catalog/track-signals98",
                  "assets/catalog/driver-compound-models98", "assets/catalog/driver-industry-models98",
                  "assets/effects/surveyor-displacement"):
    root = stage_asset_member(payload, directory)
    if root.is_dir():
        for path in sorted(root.rglob("*")):
            if path.is_file():
                destination = directory + "/" + path.relative_to(root).as_posix()
                fix11_content.append(dict(file=str(path), destination=destination, sha256=sha(path)))
for member in ("surveyor-animated98.bin.gz", "surveyor-composite-shapes98.json.gz", "surveyor-industry-shapes98.json.gz"):
    destination = "assets/catalog/" + member
    path = stage_asset_member(payload, destination)
    if path.is_file():
        fix11_content.append(dict(file=str(path), destination=destination, sha256=sha(path)))
stage_manifest = json.loads((payload / "package-manifest.json").read_bytes())
for member in stage_manifest.get("importedContentArt", []):
    destination = "ui/" + member["path"]
    path = payload / destination
    if path.stat().st_size != member["bytes"] or sha(path) != member["sha256"]:
        raise ValueError("The Android Imported Content sprite differs from the Windows stage")
    fix11_content.append(dict(file=str(path), destination=destination, sha256=member["sha256"]))
if "baseboardEdgeTextures" in stage_manifest:
    fix11_content.extend(baseboard_edge_members98(payload))
verify_android_stock_runtime_splines98(payload, stage_manifest, fix11_content)
for marker in stage_manifest.get("mapMarkerTextures", []):
    path = stage_asset_member(payload, marker["path"])
    if path.stat().st_size != marker["bytes"] or sha(path) != marker["sha256"]:
        raise ValueError("The Android map marker texture differs from the desktop stage")
    fix11_content.append(dict(file=str(path), destination=marker["path"], sha256=marker["sha256"]))
if industry_runtime := stage_manifest.get("driverIndustryRuntime"):
    destination = "assets/catalog/driver-industry-runtime98.json.gz"
    path = stage_asset_member(payload, destination)
    if path.stat().st_size != industry_runtime["bytes"] or sha(path) != industry_runtime["sha256"]:
        raise ValueError("The Android Driver industry catalogue differs from the desktop stage")
    fix11_content.append(dict(file=str(path), destination=destination, sha256=industry_runtime["sha256"]))
if vehicle_types := stage_manifest.get("driverVehicleTypes"):
    destination = "assets/" + vehicle_types["path"]
    path = stage_asset_member(payload, destination)
    if path.stat().st_size != vehicle_types["bytes"] or sha(path) != vehicle_types["sha256"]:
        raise ValueError("The Android Driver vehicle types differ from the desktop stage")
    content = [row for row in content if row["destination"] != destination]
    fix11_content.append(dict(file=str(path), destination=destination, sha256=vehicle_types["sha256"]))
fix11_content.extend(fresh_session_members98(payload, stage_asset_member))
content = content + fix11_content''')
anchor = "rows = json.loads((desktop/'sources.json').read_text())['sources']"
assert anchor not in text
upstream_call = 'exec(compile(source, str(upstream), "exec"))'
assert text.count(upstream_call) == 1
for original, replacement in {
    "payload / directory": "stage_asset_member(payload, directory)",
    "payload / name": "stage_asset_member(payload, name)",
    "payload / 'assets/maps/rosworth-vale-sp2'": "stage_asset_member(payload, 'assets/maps/rosworth-vale-sp2')",
    "payload / 'assets/catalog/world-materials97f12'": "stage_asset_member(payload, 'assets/catalog/world-materials97f12')",
    "path.relative_to(payload).as_posix()": "stage_asset_destination(payload, path)",
    'payload / "assets/catalog/surveyor/surveyor-trackside-offsets98.json"':
        'stage_asset_member(payload, "assets/catalog/surveyor/surveyor-trackside-offsets98.json")',
    'payload / "assets/catalog/surveyor-trackside-offsets98.json"':
        'stage_asset_member(payload, "assets/catalog/surveyor-trackside-offsets98.json")',
    'payload / "assets/sounds/ui/navpoint-complete.wav"':
        'stage_asset_member(payload, "assets/sounds/ui/navpoint-complete.wav")',
    "offsets.relative_to(payload).as_posix()": "stage_asset_destination(payload, offsets)",
    "navigation_sound.relative_to(payload).as_posix()": "stage_asset_destination(payload, navigation_sound)",
}.items():
    assert original in text, original
    text = text.replace(original, replacement)
text = text.replace(upstream_call, '''anchor = "rows = json.loads((desktop/'sources.json').read_text())['sources']"
assert source.count(anchor) == 1
source = source.replace(anchor, """deployment98 = out/'files/src/Game/Android/Integration/VerifiedContentDeployment.cs'
deployment98.write_text(source_generated(deployment98.read_text(encoding='utf-8-sig')),encoding='utf-8')
apply_frame_rate98(out/'files/src/Game/Android/AndroidGraphicsSurface.cs')
apply_contact_shadow_gles98(out/'files/src/Game/Android/GameShell/GlesGateway.cs')
apply_driver_text_owners98(out/'files/src/Game/Android/GameShell/TrainzLabWindow.AndroidPlatform.cs', desktop)
apply_pinned_android_layout98(out)
# Keep the frozen r410 and earlier Android diagnostic recipes reproducible.
revision98 = desktopTag.removeprefix('r98-').split('-', 1)[0]
if revision98.isdecimal() and int(revision98) >= 411:
    apply_android_host_failures98(out)
if revision98.isdecimal() and int(revision98) >= 441:
    apply_android_input_callback_owners98(out)
    apply_android_surface_loss_retry98(out)
if revision98.isdecimal() and int(revision98) >= 442:
    apply_android_window_admission_loss98(out)
    apply_android_inactive_key_ownership98(out)
    apply_android_failed_frame_shutdown98(out)
if revision98.isdecimal() and int(revision98) >= 471:
    apply_android_ui_followup_r47098(out)
if revision98.isdecimal() and int(revision98) >= 479:
    apply_android_content_host_followup98(out)
    apply_android_ui_crossport_r47898(out)
if revision98.isdecimal() and int(revision98) >= 488:
    apply_android_driver_handbrake_key98(out)
if revision98.isdecimal() and int(revision98) >= 489:
    apply_android_fatal_screen98(out)
    apply_android_local_kuid_picker98(out)
if revision98.isdecimal() and int(revision98) >= 492:
    apply_android_fatal_and_picker_back98(out)
    apply_android_local_content_restart_host98(out, desktop)
    apply_android_prepared_kuid_folder_host98(out, desktop)
    apply_android_raw_classic_consist_host98(out, desktop)
    apply_android_raw_classic_ground_host98(out, desktop)
if revision98.isdecimal() and int(revision98) >= 757:
    apply_android_folder_only_import_picker98(out)
""" + anchor)
anchor = "newProps.write(out/'NewContent.props', encoding='utf-8')"
assert source.count(anchor) == 1
source = source.replace(anchor, anchor + """
blob_compaction98 = apply_android_blob_compaction98(
    out/'files/src/Game/Android/ShellApp/TrainzLab.Android.Shell.csproj', package['Files'])
""")
anchor = "logicalFiles=len(indexed), contentChanges=changes,"
assert source.count(anchor) == 1
source = source.replace(anchor, "logicalFiles=len(indexed), contentBlobCompaction=blob_compaction98, contentChanges=changes,")
if revision.isdecimal() and int(revision) >= 479:
    anchor = "command.extend(['-p:Version=0.9.7', '-p:AssemblyVersion=0.9.7.0', '-p:FileVersion=0.9.7.0'])"
    assert source.count(anchor) == 1
    source = source.replace(anchor, "command.extend(['-p:Version=0.9.8', '-p:AssemblyVersion=0.9.8.0', "
                                    "'-p:FileVersion=0.9.8.0', '-p:InformationalVersion=0.9.8', "
                                    "'-p:IncludeSourceRevisionInInformationalVersion=false'])")
if os.environ.get("BUILD98_ANDROID_PAIRED_STAGE"):
    from android_paired_stage98 import patch_android_pair_recipe98
    source = patch_android_pair_recipe98(source)
exec(compile(source, str(upstream), "exec"))''')
exec(compile(text, str(recipe), "exec"), {"__file__": str(recipe), "source_generated": source_generated,
    "apply_frame_rate98": apply_frame_rate98, "apply_contact_shadow_gles98": apply_contact_shadow_gles98,
    "apply_driver_text_owners98": apply_driver_text_owners98,
    "apply_android_host_failures98": apply_android_host_failures98,
    "apply_android_input_callback_owners98": apply_android_input_callback_owners98,
    "apply_android_surface_loss_retry98": apply_android_surface_loss_retry98,
    "apply_android_window_admission_loss98": apply_android_window_admission_loss98,
    "apply_android_inactive_key_ownership98": apply_android_inactive_key_ownership98,
    "apply_android_failed_frame_shutdown98": apply_android_failed_frame_shutdown98,
    "apply_android_ui_followup_r47098": apply_android_ui_followup_r47098,
    "apply_android_content_host_followup98": apply_android_content_host_followup98,
    "apply_android_ui_crossport_r47898": apply_android_ui_crossport_r47898,
    "apply_android_driver_handbrake_key98": apply_android_driver_handbrake_key98,
    "apply_android_fatal_screen98": apply_android_fatal_screen98,
    "apply_android_local_kuid_picker98": apply_android_local_kuid_picker98,
    "apply_android_fatal_and_picker_back98": apply_android_fatal_and_picker_back98,
    "apply_android_local_content_restart_host98": apply_android_local_content_restart_host98,
    "apply_android_prepared_kuid_folder_host98": apply_android_prepared_kuid_folder_host98,
    "apply_android_raw_classic_consist_host98": apply_android_raw_classic_consist_host98,
    "apply_android_raw_classic_ground_host98": apply_android_raw_classic_ground_host98,
    "apply_android_folder_only_import_picker98": apply_android_folder_only_import_picker98,
    "apply_pinned_android_layout98": apply_pinned_android_layout98,
    "apply_android_blob_compaction98": apply_android_blob_compaction98,
    "stage_asset_member": stage_asset_member, "stage_asset_destination": stage_asset_destination, "revision": revision,
    "baseboard_edge_members98": baseboard_edge_members98, "fresh_session_members98": fresh_session_members98,
    "verify_android_stock_runtime_splines98": verify_android_stock_runtime_splines98})
