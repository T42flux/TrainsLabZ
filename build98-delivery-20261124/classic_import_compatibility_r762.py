"""Integrate legacy rail bridge end cells, electric cab binding and bulk Product metadata."""

for supplier in (
    "classic_rail_bridge_end_cells98.py",
    "classic_prepared_cab_vm_restore98.py",
    "classic_electric_static_cab_controls98.py",
    "classic_bulk_product_filename98.py",
):
    source = patch_path.parent / supplier
    exec(compile(source.read_text(encoding="utf-8"), str(source), "exec"))
