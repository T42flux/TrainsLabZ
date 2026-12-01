"""Compose the Highland route banks, junction journal and Woodchips roster."""

for supplier_name in (
    "highland_surveyor_native_bundle561.py",
    "highland_surveyor_junction_edit98.py",
    "highland_woodchips_gondola_roster98.py",
):
    supplier = patch_path.with_name(supplier_name)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
