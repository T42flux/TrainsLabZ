"""Keep route-owned session data under its real root and validate the selection keys."""

for supplier in ("r702_authored_profile_driver_root98.py", "classic_authored_session_identity98.py"):
    source = patch_path.with_name(supplier)
    exec(compile(source.read_text(encoding="utf-8"), str(source), "exec"))
