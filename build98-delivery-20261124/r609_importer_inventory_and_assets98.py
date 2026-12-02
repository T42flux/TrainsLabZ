"""Bind Highland terrain edits and maintain the imported asset inventory."""

for filename in (
    "local_route_inventory_retirement_r60798.py",
    "imported_content_refresh_route_admission_r60798.py",
    "local_kuid_dependency_readback_r60798.py",
    "prepared_electric_loose_provenance_r60698.py",
    "local_kuid_publish_owned_textures_r60898.py",
    "android_base_dependency_removal_r60898.py",
    "android_local_consist_removal_r60898.py",
    "highland_saved_terrain_scenery_r60898.py",
    "highland_saved_scenery_sound_r60898.py",
):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
