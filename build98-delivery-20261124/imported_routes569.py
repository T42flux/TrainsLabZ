"""Compose the real Highland profile4 preview and the exact Northbay and Halt corrections."""

for supplier_name in (
    "highland_surveyor_roster98.py",
    "highland_surveyor_roster_resolved_preview98.py",
    "highland_surveyor_roster_host98.py",
    "highland_halt_train_command98.py",
    "northbay_water_mesh_seek98.py",
    "northbay_water_tank_pose98.py",
):
    supplier = patch_path.with_name(supplier_name)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
