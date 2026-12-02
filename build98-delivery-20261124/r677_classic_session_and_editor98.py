"""Keep unavailable map stock on save, author local sessions, and verify the editor's sound mapping."""

for supplier in ("classic_route_editor_retained_trains98.py", "classic_editor_sound_mapping_pin98.py",
                 "r676_surveyor_focus_drain98.py", "classic_local_sessions98.py"):
    source = patch_path.parent / supplier
    exec(compile(source.read_bytes(), str(source), "exec"))
