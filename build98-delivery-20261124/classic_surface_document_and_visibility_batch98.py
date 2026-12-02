"""Wire vehicle surfaces, portable scene documents and mode-specific trackside drawing."""

for filename in (
    "classic_source_vehicle_materials98.py",
    "prepared_runtime_scene_archive98.py",
    "classic_trackside_visibility98.py",
):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
