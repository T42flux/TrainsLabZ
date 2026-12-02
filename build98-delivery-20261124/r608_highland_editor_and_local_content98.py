"""Integrate Highland editor, desktop restart intake and portable consist support."""

for filename in (
    "highland_retained_session_rules_r60798.py",
    "highland_retained_driver_commands_r60898.py",
    "highland_route_editor_resume_r60798.py",
    "desktop_local_content_restart_r60698.py",
    "local_kuid_consists_r60798.py",
    "surveyor_local_consist_palette_r60698.py",
):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
