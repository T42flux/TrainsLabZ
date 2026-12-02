"""Correct importer and renderer failures observed in the r726 checks."""

for filename in (
    "classic_passive_vehicle_prepared_texture_paths98.py",
    "classic_passive_vehicle_archive_refs98.py",
    "classic_imported_spline_path_validation98.py",
):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
