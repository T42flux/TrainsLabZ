"""Admit passive boards and preserve declared styling on rigid Classic signals."""

for filename in ("classic_no_limit_track_boards98.py", "classic_signal_legacy_font_metadata98.py"):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
