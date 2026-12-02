"""Publish prepared route companions, expose library controls, and retain route-owned track data."""

for supplier in ("prepared_scene_library_controls98.py", "prepared_runtime_scene_normalize_kuid98.py",
                 "prepared_scene_companions98.py", "classic_editor_bridge_provenance98.py",
                 "classic_passive_trackside_packs98.py"):
    source = patch_path.parent / supplier
    exec(compile(source.read_bytes(), str(source), "exec"))
