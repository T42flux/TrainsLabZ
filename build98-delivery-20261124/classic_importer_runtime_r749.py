"""Compose verified Classic rule, texture, progressive mesh and scenery readers."""

for name in (
    "classic_typed_rule_providers98.py",
    "classic_ground_metadata_masked_alpha98.py",
    "classic_progressive_mesh_projection98.py",
    "classic_imported_scenery_smoke_locators98.py",
):
    supplier = patch_path.with_name(name)
    exec(compile(supplier.read_text(encoding="utf-8-sig"), str(supplier), "exec"))
