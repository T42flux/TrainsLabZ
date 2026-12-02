"""Honor absent diesel audio and publish same-volume stock links with bounded workers."""

for supplier in ("prepared_basic_diesel_sound_absence98.py", "prepared_view_parallel_links98.py"):
    source = patch_path.parent / supplier
    exec(compile(source.read_bytes(), str(source), "exec"))
