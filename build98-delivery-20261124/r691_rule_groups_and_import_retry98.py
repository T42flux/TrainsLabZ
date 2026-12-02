"""Expose executable session-rule groups and retry transient prepared-package publication."""

for supplier in ("classic_local_rule_availability98.py", "prepared_member_rename_retry98.py"):
    source = patch_path.parent / supplier
    exec(compile(source.read_bytes(), str(source), "exec"))
