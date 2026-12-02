"""Admit passive Engine aliases and authored speedboards and respect a modal in Surveyor."""

for supplier in ("r670_classic_passive_engine_source98.py", "local_authored_speedboards_r67298.py",
                 "r670_stock_surveyor_report_input98.py"):
    source = patch_path.parent / supplier
    exec(compile(source.read_bytes(), str(source), "exec"))
