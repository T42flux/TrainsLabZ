"""Report verified profile dependencies and persist the first-save point banks."""

for filename in (
    "partitioned_profile_dependency_inventory_r61698.py",
    "northbay_first_save_vertices98.py",
):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
