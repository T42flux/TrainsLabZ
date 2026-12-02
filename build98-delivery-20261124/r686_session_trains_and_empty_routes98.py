"""Carry player-created session trains and authenticate the identity floor on empty routes."""

for supplier in ("classic_local_session_trains98.py", "prepared_route_empty_identity_floor98.py"):
    source = patch_path.parent / supplier
    exec(compile(source.read_bytes(), str(source), "exec"))
