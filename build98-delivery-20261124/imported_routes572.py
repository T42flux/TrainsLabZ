"""Compose normal Highland editor entry and the Northbay Log Deck runtime."""

for supplier_name in (
    "highland_surveyor_menu_source98.py",
    "highland_halt_source_overlay572.py",
    "northbay_log_deck_runtime98.py",
):
    supplier = patch_path.with_name(supplier_name)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
