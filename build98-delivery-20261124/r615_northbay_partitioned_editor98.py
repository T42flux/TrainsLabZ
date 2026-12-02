"""Connect observed profile receipts and source-backed editor and rule owners."""

for filename in (
    "partitioned_native_profile_capture_aliases_r61398.py",
    "northbay_first_save_rule_runtime98.py",
    "northbay_first_save_editor98.py",
    "partitioned_profile_import_controls_r61598.py",
):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
