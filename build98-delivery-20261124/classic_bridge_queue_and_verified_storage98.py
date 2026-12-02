"""Apply route bridge admission, raw queue import, and verified storage reuse."""

for filename in (
    "classic_route_pair_bridge_admission98.py",
    "classic_source_resource_queues98.py",
    "prepared_view_verified_copy_bank98.py",
):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
