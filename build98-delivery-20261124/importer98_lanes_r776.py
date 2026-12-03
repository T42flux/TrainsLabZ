"""Combine the original-road receivers and guarded spline material fixes over numbered r775."""

for name in ("importer98_external_spline_bump_owner_r775.py",
             "importer98_a_surveyor_specular_lookup_r775.py",
             "importer98_c_road_positive_trial_r775.py",
             "importer98_c_road_shared_knot_r775.py",
             "importer98_c_road_height_r775.py",
             "importer98_a_carz_material_mode_r775.py",
             "importer98_a_ft2e_mip_order_r775.py"):
    source = patch_path.parent / name
    exec(compile(source.read_text(encoding="utf-8-sig"), str(source), "exec"))
