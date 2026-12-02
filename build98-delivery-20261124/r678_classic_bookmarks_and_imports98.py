"""Keep camera-only Classic edits on their verified rail banks and publish signal coronas."""

for supplier in ("classic_route_editor_bookmark_playtest98.py", "classic_local_session_recovery98.py",
                 "r677_user_empty_driver_camera98.py", "local_signal_corona_publication98.py"):
    source = patch_path.parent / supplier
    exec(compile(source.read_bytes(), str(source), "exec"))
