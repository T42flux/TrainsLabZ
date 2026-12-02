"""Integrate Classic profile, compact import and steam cab paths."""

for filename in (
    "classic_profile_dat_layouts98.py",
    "classic_import_compact_owners98.py",
    "opus_roaming_teleport98.py",
    "classic_steam_native_driver_batch98.py",
):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
