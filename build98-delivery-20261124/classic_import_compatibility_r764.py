"""Bind imported route tracks and the original manual junction asset kind."""

for supplier in (
    "classic_raw_route_rail_companions98.py",
    "classic_manual_junction_loose98.py",
):
    source = patch_path.parent / supplier
    exec(compile(source.read_text(encoding="utf-8"), str(source), "exec"))
