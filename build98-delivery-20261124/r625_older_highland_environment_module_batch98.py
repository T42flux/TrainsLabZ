"""Integrate the older Highland Classic environment and saved Driver Module."""

for filename in ("r625_older_highland_world_environment98.py", "r625_older_highland_driver_module98.py"):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
