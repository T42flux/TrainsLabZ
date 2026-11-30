"""Integrate the reported Northbay rail gaps with the private route map and scenery fixes."""

for supplier_name in (
    "northbay_fitted_rail98.py",
    "external_native_map_terrain98.py",
    "highland_static_expansion98.py",
    "highland_compound_driver98.py",
    "highland_compound_presentation_alias98.py",
    "highland_procedural_cap_tangent98.py",
):
    supplier_path = patch_path.with_name(supplier_name)
    supplier_context = dict(patch_path=supplier_path, add=add, edit=edit, source_path=source_path)
    exec(compile(supplier_path.read_text(encoding="utf-8"), str(supplier_path), "exec"), supplier_context)
