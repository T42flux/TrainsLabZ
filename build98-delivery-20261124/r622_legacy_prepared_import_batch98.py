"""Integrate the prepared map transports and exact older Highland source readers."""

for filename in (
    "r622_legacy_map_transfer98.py",
    "r622_legacy_highland_splines98.py",
    "r622_older_highland_first_save98.py",
):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
