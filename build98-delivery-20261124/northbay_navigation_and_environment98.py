"""Integrate Northbay's exact navigation records and original world lighting."""

for name in ("northbay_track_navigation98.py", "northbay_world_environment98.py"):
    supplier = patch_path.with_name(name)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
