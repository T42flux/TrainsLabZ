"""Integrate the Classic compatibility batch and Windows file and folder pickers."""

for supplier in ("classic_import_compatibility_r752.py", "windows_local_import_selection98.py"):
    source = patch_path.with_name(supplier)
    exec(compile(source.read_text(encoding="utf-8"), str(source), "exec"))
