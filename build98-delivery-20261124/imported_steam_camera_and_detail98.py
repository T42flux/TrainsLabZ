"""Integrate source cab controls and Garratt attachment LOD as one batch."""

for supplier in ("imported_cab_control_owner98.py", "garratt_attachment_lod98.py"):
    path = patch_path.with_name(supplier)
    exec(compile(path.read_text(encoding="utf-8"), str(path), "exec"))
