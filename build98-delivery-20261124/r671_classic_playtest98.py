"""Integrate Classic route loading, imported light sources and origin editing."""

for supplier in ("classic_catalogue_switch98.py", "classic_supplemental_lamp_pins98.py",
                 "classic_local_free_drive98.py", "r670_stock_world_origin_add_move98.py"):
    source = patch_path.parent / supplier
    exec(compile(source.read_bytes(), str(source), "exec"))
