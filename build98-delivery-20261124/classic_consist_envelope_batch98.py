"""Admit the full Classic CDP envelope and retain actionable inbox diagnostics."""

for filename in ("classic_source_consist_span98.py", "classic_source_consist_envelope98.py",
                 "classic_consist_diagnostics_fix98.py"):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
