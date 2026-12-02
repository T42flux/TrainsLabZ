"""Adopt three-part horns and the authored Classic track and route receipt fixes."""

for filename in (
    "classic_single_leaf_track_preview98.py",
    "classic_prepared_map_null_reference98.py",
    "classic_horn_three_part98.py",
):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
