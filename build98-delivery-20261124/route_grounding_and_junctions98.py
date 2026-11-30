"""Integrate Northbay grounded roads/junctions and Highland's starting steam pair and tanker."""

for name in ("external_road_grounding98.py", "source_owned_junction_binding98.py",
             "highland_gatx_roster98.py", "highland_c41_starting_pair98.py"):
    supplier = patch_path.with_name(name)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
