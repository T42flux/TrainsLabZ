"""Integrate Classic spline, trackside, route-folder and formation imports."""

for filename in (
    "classic_container_owner_identity98.py",
    "classic_text_consist_import98.py",
    "classic_source_spline_geometry98.py",
    "classic_source_splines98.py",
    "classic_source_bridge98.py",
    "classic_local_bridge_receiver98.py",
    "classic_source_trackside98.py",
    "classic_spline_trackside_dispatch98.py",
    "windows_prepared_scene_root_inbox98.py",
    "surveyor_versioned_spline_palette_names98.py",
):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
