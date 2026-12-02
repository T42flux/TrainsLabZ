"""Open the route's original map banks in Surveyor and resolve Classic signal actors in Driver."""

for supplier in ("classic_route_editor98.py", "classic_signal_alias_ownership98.py",
                 "classic_script_registration98.py"):
    source = patch_path.parent / supplier
    exec(compile(source.read_bytes(), str(source), "exec"))
