"""Compose the source-backed Northbay destinations and Highland towers together."""

for supplier_name in ("northbay_fixed_driver_destinations98.py", "highland_support_towers98.py"):
    supplier = patch_path.with_name(supplier_name)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
