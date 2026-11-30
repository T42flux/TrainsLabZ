"""Integrate the private route owner and environment data for the combined Windows check."""

for supplier_name in (
    "northbay_industry_source98.py",
    "highland_placement_base98.py",
    "highland_track_targets98.py",
    "highland_world_environment98.py",
    "highland_procedural_subdivision_limit98.py",
):
    supplier_path = patch_path.with_name(supplier_name)
    supplier_context = dict(patch_path=supplier_path, add=add, edit=edit, source_path=source_path)
    exec(compile(supplier_path.read_text(encoding="utf-8"), str(supplier_path), "exec"), supplier_context)
