"""Keep source-owned editor audio and reproduce the original ruler distance behaviors."""

for supplier_name in ("r651_classic_editor_sound_remap98.py", "surveyor_ruler_minimum_r65098.py"):
    supplier_path = patch_path.with_name(supplier_name)
    exec(compile(supplier_path.read_text(encoding="utf-8"), str(supplier_path), "exec"))
