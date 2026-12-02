"""Compose the authored origin initial values, live settings, and native save path."""

for filename in (
    "r643_surveyor_origin_source_defaults98.py",
    "r643_surveyor_origin_live_world98.py",
    "r643_surveyor_origin_native_save98.py",
):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
