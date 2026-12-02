"""Integrate Highland typed setup and Android/Windows importer fixes."""

for filename in (
    "highland_typed_driver_setup_r60698.py",
    "local_kuid_traincar_dependencies_r60698.py",
    "android_surveyor_route_folder_intake_r60698.py",
    "local_route_retired_reimport_r60698.py",
):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
