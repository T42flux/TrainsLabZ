"""Bind local session messages and prepared wagon resource filters at their shared owners."""

for supplier in ("classic_local_session_rules98.py", "r687_prepared_resource_queue_filters98.py"):
    source = patch_path.parent / supplier
    exec(compile(source.read_bytes(), str(source), "exec"))
