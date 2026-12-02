"""Integrate the platform, Surveyor Get and steam HUD fixes in their guarded order."""

for supplier in ("claude_spline_platform_hud98.py", "classic_other_spline_end_roles98.py"):
    path = patch_path.with_name(supplier)
    exec(compile(path.read_text(encoding="utf-8-sig"), str(path), "exec"))
