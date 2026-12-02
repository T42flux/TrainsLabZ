"""Admit queued content after its dependencies arrive and validate imported duplicates."""

for filename in (
    "local_kuid_inbox_dependencies_r60298.py",
    "local_route_missing_ground_retry_r60298.py",
    "local_route_validate_duplicate_admission_r60298.py",
):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
