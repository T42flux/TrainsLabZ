"""Resolve signal slots through their saved actor and admit native-size local paint."""

for supplier in ("classic_signal_map_names98.py", "local_ground_palette_extents98.py"):
    source = patch_path.parent / supplier
    exec(compile(source.read_bytes(), str(source), "exec"))
