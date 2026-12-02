"""Recover stale packed inbox drops and import the verified Trainz 12 texture layout."""

for supplier in ("classic_packed_inbox_recovery98.py", "classic_ts12_jirf_baked_texture98.py"):
    source = patch_path.parent / supplier
    exec(compile(source.read_text(encoding="utf-8"), str(source), "exec"))
