"""Admit portable signals and restore verified empty edited Driver sessions."""

for supplier in ("local_authored_signals98.py", "r675_user_empty_driver_save98.py",
                 "classic_route_editor_save_name98.py", "prepared_runtime_scene_import98.py"):
    source = patch_path.parent / supplier
    exec(compile(source.read_bytes(), str(source), "exec"))
