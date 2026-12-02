"""Integrate legacy map intake and the reviewed Driver/Surveyor UI batch."""

for filename in (
    "ui_fix_batch98.py",
    "r620_ui_time_cancel98.py",
    "r620_driver_review98.py",
    "r620_surveyor_review98.py",
    "r620_legacy_map_inventory98.py",
    "r620_partitioned_profile_empty_vtx98.py",
    "r620_legacy_vehicle13_98.py",
):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
