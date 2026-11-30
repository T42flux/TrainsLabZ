"""Mount Northbay's original physical trackside models and retain exact paint blends."""

for name in ("northbay_physical_trackside98.py", "surveyor_repeated_paint_slots98.py"):
    supplier = patch_path.with_name(name)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
