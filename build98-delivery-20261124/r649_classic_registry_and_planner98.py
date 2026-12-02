"""Use original Northbay target coordinates and the stock AI planner’s observed messages."""

for supplier_name in ("r649_northbay_shared_registry98.py", "driver_planner_notice98.py"):
    supplier_path = patch_path.with_name(supplier_name)
    exec(compile(supplier_path.read_text(encoding="utf-8"), str(supplier_path), "exec"))
