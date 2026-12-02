"""Adopt the reviewed Classic importer suppliers together over r743."""

for name in (
    "claude_importer_general98.py",
    "classic_privileges98.py",
    "classic_imported_dependency_aliases98.py",
    "classic_imported_scenery98.py",
    "classic_spline_roles_and_invisible98.py",
    "classic_trackside_import_fields98.py",
    "classic_matl10398.py",
    "classic_source_product_icon98.py",
):
    supplier = patch_path.parent / name
    exec(compile(supplier.read_text(encoding="utf-8-sig"), str(supplier), "exec"))
