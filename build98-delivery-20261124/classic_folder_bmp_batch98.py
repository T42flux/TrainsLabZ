"""Compose ordinary prepared folder intake and Classic BMP source decoding."""

for filename in ("windows_prepared_kuid_folder98.py", "classic_source_ground_bmp98.py"):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
