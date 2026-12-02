"""Integrate Classic route Grid binding, raw baked textures and untiled Product images."""

for supplier in (
    "classic_raw_route_grid_paint98.py",
    "classic_ts12_jirf_bgra_textures98.py",
    "classic_bulk_product_untiled98.py",
):
    source = patch_path.parent / supplier
    exec(compile(source.read_text(encoding="utf-8"), str(source), "exec"))
