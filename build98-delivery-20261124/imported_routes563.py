"""Compose the Highland OBS projection, exact profile retention and baggage car."""

for supplier_name in (
    "highland_surveyor_obs_editor98.py",
    "highland_surveyor_profile_retention98.py",
    "highland_pullman_baggage_roster98.py",
):
    supplier = patch_path.with_name(supplier_name)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
