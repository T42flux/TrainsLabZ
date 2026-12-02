"""Apply the bounded placement and cab receivers for source-backed Classic steam."""

for filename in ("classic_steam_native_placement98.py", "classic_steam_driver_cab98.py",
                 "classic_steam_cab_vm_checkpoint98.py"):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
