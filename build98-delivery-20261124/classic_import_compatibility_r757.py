"""Apply folder-only player intake and retain the exact Classic vehicle mounts."""

for supplier in (
    "windows_kuid_folder_import98.py",
    "windows_import_owner_root98.py",
    "classic_pantograph_mount_count98.py",
):
    source = patch_path.with_name(supplier)
    exec(compile(source.read_text(encoding="utf-8"), str(source), "exec"))
