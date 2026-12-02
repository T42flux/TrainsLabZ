"""Integrate route-owned sessions and consistent Railyard information measurement."""

for supplier in ("classic_authored_profile_catalogues98.py", "r701_cargo_railyard_info98.py"):
    source = patch_path.with_name(supplier)
    exec(compile(source.read_text(encoding="utf-8"), str(source), "exec"))
