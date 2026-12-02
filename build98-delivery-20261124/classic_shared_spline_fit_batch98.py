"""Fit explicit spline parts and admit authored ChunkyTrack profiles."""
for filename in (
    "classic_trackside_name_fallback98.py",
    "classic_imported_spline_roles98.py",
    "classic_source_chunky_track98.py",
):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
