"""Admit independently supplied Classic vehicle audio and animated truck sources."""

for filename in ("classic_source_diesel_audio98.py", "classic_source_animated_bogies98.py"):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
