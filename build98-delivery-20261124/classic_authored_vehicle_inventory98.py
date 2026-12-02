"""Retain imported vehicle physics during session binding and keep library browsing read-only."""

for supplier in ("classic_authored_prepared_vehicle98.py", "local_mixed_vehicle_inventory_read98.py"):
    source = patch_path.with_name(supplier)
    exec(compile(source.read_text(encoding="utf-8"), str(source), "exec"))
