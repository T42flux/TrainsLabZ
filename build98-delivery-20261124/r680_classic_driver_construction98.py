"""Resolve verified unchanged route attachments and junctions when entering Driver."""

for supplier in ("classic_route_editor_original_attachments98.py", "classic_editor_unchanged_junctions98.py",
                 "classic_external_scenery_runtime98.py", "local_signal_revision_binding98.py"):
    source = patch_path.parent / supplier
    exec(compile(source.read_bytes(), str(source), "exec"))
