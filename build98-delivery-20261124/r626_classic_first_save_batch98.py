"""Integrate the shared saved Driver Module and the captured Northbay Portal actor."""

for filename in ("r626_northbay_first_save_driver_module98.py", "r627_northbay_first_save_portal_actor98.py"):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
