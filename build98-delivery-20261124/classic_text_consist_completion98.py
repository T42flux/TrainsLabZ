"""Admit prepared text consists and retain binary preview behavior."""

for filename in ("classic_text_consist_portable_gate98.py", "classic_text_consist_preview_guard98.py"):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
