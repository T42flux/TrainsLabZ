"""Integrate byte-preserving profile intake and the exact Northbay DAT4 reader."""

for filename in ("partitioned_native_profile_app_intake98.py", "northbay_first_save_state98.py"):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
