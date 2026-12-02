"""Integrate Classic source scenery, route session authoring and the turntable camera fix."""

for filename in (
    "classic_static_im98.py",
    "classic_source_scenery_materials98.py",
    "classic_static_scenery_package98.py",
    "classic_static_scenery_dispatch98.py",
    "driver_turntable_world_camera98.py",
    "driver_turntable_camera_radius98.py",
    "classic_route_rule_draft98.py",
):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
