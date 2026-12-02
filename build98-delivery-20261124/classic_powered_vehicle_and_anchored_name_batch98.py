"""Admit supported raw diesel stock and independently authored signal name bindings."""

for filename in ("classic_source_basic_diesel98.py", "classic_anchored_world_signal_names98.py"):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
