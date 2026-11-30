"""Integrate the verified Highland normal Driver inputs over the paired route source."""

for supplier_name in (
    "highland_procedural_render_curve98.py",
    "highland_procedural_source_layout98.py",
    "highland_unplaced_attachments98.py",
    "highland_junction_topology98.py",
    "highland_navigation_turntable_knots98.py",
    "highland_speedboard_coordinates98.py",
    "highland_trackside_decoration_identity98.py",
    "highland_signal_turntable_knots98.py",
):
    supplier_path = patch_path.with_name(supplier_name)
    context = dict(patch_path=supplier_path, add=add, edit=edit, source_path=source_path)
    exec(compile(supplier_path.read_text(encoding="utf-8"), str(supplier_path), "exec"), context)
