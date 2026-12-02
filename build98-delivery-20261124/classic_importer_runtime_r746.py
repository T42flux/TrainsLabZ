"""Integrate source-proven corrections from the Classic importer census and fixture pass."""

for name in (
    "classic_imported_scenery_atch98.py",
    "classic_spline_material_alias_followup98.py",
    "classic_legacy_license_encoding98.py",
    "classic_jpeg_material98.py",
    "classic_fixed_track_route98.py",
    "classic_electric_bogey_placements98.py",
    "classic_electric_native_headlights98.py",
):
    supplier = patch_path.parent / name
    exec(compile(supplier.read_text(encoding="utf-8-sig"), str(supplier), "exec"))
