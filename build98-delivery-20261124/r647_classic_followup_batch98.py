"""Integrate the authored World Origin save flow and stock Load/Unload admission fixes."""

for supplier_name in ("r643_surveyor_origin_world_binding98.py", "driver_industry_load_decline98.py"):
    supplier_path = patch_path.with_name(supplier_name)
    exec(compile(supplier_path.read_text(encoding="utf-8"), str(supplier_path), "exec"))
