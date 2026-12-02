"""Keep hidden track objects registered and bind prepared truck surfaces in Railyard."""

for filename in ("classic_trackside_visibility_occurrences98.py", "railyard_prepared_bump_textures98.py"):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
