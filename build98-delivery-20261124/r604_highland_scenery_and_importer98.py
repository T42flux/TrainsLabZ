"""Carry Highland scenery edits into Driver and admit the installed stock road alias."""

for filename in (
    "highland_saved_scenery_driver_r60498.py",
    "local_kuid_bridge_road_alias_r60398.py",
):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
