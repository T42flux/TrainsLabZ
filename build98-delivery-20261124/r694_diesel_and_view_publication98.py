"""Admit basic prepared diesels and reuse parent directories during route-view publication."""

for supplier in ("prepared_basic_diesel98.py", "prepared_view_parent_directories98.py"):
    source = patch_path.parent / supplier
    exec(compile(source.read_bytes(), str(source), "exec"))
