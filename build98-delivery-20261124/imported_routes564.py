"""Wire Highland's native OBS host and Northbay's water process."""

for supplier_name in ("highland_surveyor_obs_host98.py", "northbay_water_process98.py"):
    supplier = patch_path.with_name(supplier_name)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
