"""Integrate the measured Northbay spline seams and deferred-fleet guide fix."""

for supplier_name in ("northbay_spline_continuity98.py", "northbay_connected_fences98.py", "route_starter_quickdrive_tip98.py"):
    supplier_path = patch_path.with_name(supplier_name)
    supplier_context = dict(patch_path=supplier_path, add=add, edit=edit, source_path=source_path)
    exec(compile(supplier_path.read_text(encoding="utf-8"), str(supplier_path), "exec"), supplier_context)
