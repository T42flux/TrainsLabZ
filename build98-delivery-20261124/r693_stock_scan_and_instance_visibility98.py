"""Retain mounted-cargo identity in scene draws and reuse enumerated stock file metadata."""

for supplier in ("r692_instance_cargo_points98.py", "prepared_stock_enumeration98.py"):
    source = patch_path.parent / supplier
    exec(compile(source.read_bytes(), str(source), "exec"))
