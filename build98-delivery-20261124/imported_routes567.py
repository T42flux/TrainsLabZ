"""Compose Highland's saved rules and layer edits with Northbay's water filling."""

for supplier_name in (
    "highland_surveyor_lyr4_edit98.py",
    "highland_authored_rules98.py",
    "highland_surveyor_authored_rule_source98.py",
    "northbay_water_filling98.py",
):
    supplier = patch_path.with_name(supplier_name)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
