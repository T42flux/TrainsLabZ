"""Integrate measured Northbay startup framing and the Highland track reader."""

for name in ("northbay_chase_scenery_arc98.py", "highland_surveyor_track_adapter98.py"):
    supplier = patch_path.with_name(name)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
