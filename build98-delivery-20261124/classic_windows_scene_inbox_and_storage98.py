"""Support prepared scene archives and saturated content-bank links on Windows."""

for filename in (
    "prepared_view_link_saturation98.py",
    "windows_prepared_scene_archive_inbox98.py",
):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
