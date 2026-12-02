"""Admit standalone Classic consist sources through the existing portable installer."""

for filename in ("classic_source_consists98.py", "windows_classic_consist_drop98.py"):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
