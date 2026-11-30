"""Join Northbay's trigger windows and Highland's source-backed C-41 starter."""

for supplier_name in ("northbay_track_targets98.py", "native_session_late_failure_cleanup98.py",
                      "highland_c41_free_drive98.py"):
    supplier_path = patch_path.with_name(supplier_name)
    exec(compile(supplier_path.read_text(encoding="utf-8"), str(supplier_path), "exec"))
