"""Integrate original camera controls and edited-route scenery sound identity."""

for supplier_name in ("r650_northbay_shared_editor_audio98.py", "driver_authored_map_repeat_event98.py",
                      "driver_selected_root_cab98.py", "surveyor_native_camera_placement_r64998.py",
                      "surveyor_native_camera_move_r64998.py"):
    supplier_path = patch_path.with_name(supplier_name)
    exec(compile(supplier_path.read_text(encoding="utf-8"), str(supplier_path), "exec"))
