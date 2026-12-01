"""Compose the exact Illinois Central hopper, cargo materials, and callbacks."""

for name in (
    "highland_prr_ground_profiles98.py",
    "highland_freight_loading_callbacks98.py",
    "highland_freight_empty_queues98.py",
    "highland_freight_product_textures98.py",
    "highland_illinois_hopper_roster98.py",
):
    supplier = patch_path.with_name(name)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
