"""Mount original fixed-track shapes and support authored scenery smoke schedules."""

for name in ("classic_fixed_track_shapes98.runtime.py", "classic_imported_scenery_smoke_windows98.py"):
    supplier = patch_path.parent / name
    exec(compile(supplier.read_text(encoding="utf-8-sig"), str(supplier), "exec"))
