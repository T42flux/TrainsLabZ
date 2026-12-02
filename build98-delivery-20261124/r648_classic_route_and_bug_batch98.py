"""Join shared Northbay targets and integrate verified Driver and browser follow-ups."""

for supplier_name in ("r648_northbay_shared_targets98.py", "driver_drive_schedule_decline98.py", "browser_list_wheel_drag_r64798.py"):
    supplier_path = patch_path.with_name(supplier_name)
    exec(compile(supplier_path.read_text(encoding="utf-8"), str(supplier_path), "exec"))
