"""Integrate wider Classic driver, vehicle and carried-spline compatibility."""

for supplier in (
    "classic_driver_characters98.py",
    "classic_driver_character_rule_choices98.py",
    "classic_spline_folder_icon98.py",
    "classic_legacy_rigid_road98.py",
    "classic_carried_spline_revision98.py",
    "classic_source_fixed_product98.py",
    "playtest_missing_placed_scenery_obs898.py",
    "classic_electric_authored_horn98.py",
    "classic_electric_optional_engine_build98.py",
    "classic_rigid_influences_runtime98.py",
    "classic_vehicle_numbers_runtime98.py",
    "classic_electric_cab_slots98.py",
    "classic_vehicle_number_authoring98.py",
):
    source = patch_path.with_name(supplier)
    exec(compile(source.read_text(encoding="utf-8"), str(source), "exec"))
