"""Combine the verified Highland scene inputs with the Northbay terminal correction."""

for supplier_name in (
    "northbay_fence_terminal98.py",
    "highland_turntable_visuals98.py",
    "highland_trackside_classification98.py",
    "highland_signal_registry98.py",
    "highland_track_navigation98.py",
):
    supplier_path = patch_path.with_name(supplier_name)
    supplier_context = dict(patch_path=supplier_path, add=add, edit=edit, source_path=source_path)
    exec(compile(supplier_path.read_text(encoding="utf-8"), str(supplier_path), "exec"), supplier_context)
