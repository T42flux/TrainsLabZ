"""Wire raw Classic pairs into normal intake and give players a hash workspace."""

for supplier in ("classic_raw_route_dispatch98.py", "classic_hash_workspace98.py"):
    source = patch_path.with_name(supplier)
    exec(compile(source.read_text(encoding="utf-8"), str(source), "exec"))
