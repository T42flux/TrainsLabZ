"""Integrate the four guarded suppliers for the first Classic import playtest."""

for supplier in (
    "classic_grid_route_paint98.py",
    "rosworth_spline_texture_admission98.py",
    "playtest_missing_scenery_textures98.py",
    "playtest_missing_placed_scenery98.py",
):
    source = patch_path.with_name(supplier)
    exec(compile(source.read_text(encoding="utf-8"), str(source), "exec"))
