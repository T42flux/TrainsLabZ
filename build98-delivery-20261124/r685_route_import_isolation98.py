"""Isolate companion conflicts and recognize authenticated empty object banks."""

for supplier in ("prepared_companion_isolation98.py", "prepared_route_empty_name_source98.py"):
    source = patch_path.parent / supplier
    exec(compile(source.read_bytes(), str(source), "exec"))
