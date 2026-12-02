"""Bind route-scoped ConsistData and restore verified empty authored sessions."""

for supplier in ("classic_authored_profile_consist_data_root98.py", "classic_authored_empty_user_restore98.py"):
    source = patch_path.with_name(supplier)
    exec(compile(source.read_text(encoding="utf-8"), str(source), "exec"))
