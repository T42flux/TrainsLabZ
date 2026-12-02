"""Finish the next Classic importer runtime checks over r744."""

for name in (
    "classic_trackside_ambient98.py",
    "classic_trackside_materials98.py",
    "classic_html_assets98.py",
    "classic_bridge_geometry_alias98.py",
    "classic_imported_scenery_smoke98.py",
):
    supplier = patch_path.parent / name
    exec(compile(supplier.read_text(encoding="utf-8-sig"), str(supplier), "exec"))
