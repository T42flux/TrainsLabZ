"""Complete portable formation admission and shared Classic track data bindings."""
for filename in (
    "classic_text_consist_completion98.py",
    "classic_legacy_bare_owner98.py",
    "classic_trackside_scenery_speed98.py",
    "classic_imported_rail_smooth_details98.py",
    "classic_spline_minimap_visibility98.py",
):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
