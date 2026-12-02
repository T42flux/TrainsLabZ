"""Use the shared prepared-vehicle material and audio readers on imported rolling stock."""

for supplier in ("prepared_vehicle_bump_package98.py", "prepared_classic_horn_sound98.py"):
    source = patch_path.with_name(supplier)
    exec(compile(source.read_text(encoding="utf-8"), str(source), "exec"))
