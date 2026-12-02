"""Generalize verified legacy cargo, catenary, and electric vehicle inputs."""

for supplier in (
    "classic_product_category_legacy_filename98.py",
    "classic_rigid_catenary98.py",
    "classic_rigid_influences_info98.py",
    "classic_electric_cab_attachment98.py",
    "classic_legacy_number_font_prefix98.py",
):
    source = patch_path.with_name(supplier)
    exec(compile(source.read_text(encoding="utf-8"), str(source), "exec"))
