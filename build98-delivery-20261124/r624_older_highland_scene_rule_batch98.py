"""Integrate the older Highland Map tiles and exact detached session receivers."""

for filename in ("r624_older_highland_map_terrain98.py", "r624_older_highland_first_save_rules98.py"):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
