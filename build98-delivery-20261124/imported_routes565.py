"""Compose Highland's reviewed editor cohort and expanded scenery ownership."""

for supplier_name in (
    "highland_surveyor_native_cohort98.py",
    "highland_surveyor_obs_scene98.py",
    "highland_surveyor_cohort_host98.py",
):
    supplier = patch_path.with_name(supplier_name)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
