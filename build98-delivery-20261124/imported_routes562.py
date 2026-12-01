"""Compose the Highland Surveyor and Driver track checkpoints and legacy hopper."""

for supplier_name in (
    "highland_surveyor_track_banks98.py",
    "highland_native_track_checkpoint98.py",
    "highland_saved_junction_launch98.py",
    "highland_surveyor_unnamed_junction98.py",
    "highland_legacy_coal_hopper_roster98.py",
):
    supplier = patch_path.with_name(supplier_name)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
