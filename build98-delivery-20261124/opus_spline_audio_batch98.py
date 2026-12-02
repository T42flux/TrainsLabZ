"""Build the platform, Surveyor palette and numbered steam loop fixes together."""

for filename in ("opus_platform_batch98.py", "route_spline_authoring98.py", "classic_numbered_steam_audio98.py"):
    supplier_file = patch_path.with_name(filename)
    exec(compile(supplier_file.read_text(encoding="utf-8-sig"), str(supplier_file), "exec"))
