"""Restore local list state and retain authored mesh choices for saved cargo loads."""

for supplier in ("classic_local_additional_lists98.py", "r695_saved_rigid_cargo_variants98.py"):
    source = patch_path.parent / supplier
    exec(compile(source.read_bytes(), str(source), "exec"))
