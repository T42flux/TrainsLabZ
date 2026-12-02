"""Compose Highland roster visibility and the exact Northbay night scenery."""

for supplier_name in ("highland_surveyor_roster_visibility571.py", "northbay_night_scenery98.py"):
    supplier = patch_path.with_name(supplier_name)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
