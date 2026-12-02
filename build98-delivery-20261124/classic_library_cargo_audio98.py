"""Integrate the existing-library migration, initial cargo and prepared diesel sound."""

for supplier in ("prepared_prior_view_admission98.py", "r699_fresh_initial_cargo98.py",
                 "prepared_diesel_engine_sound98.py"):
    source = patch_path.with_name(supplier)
    exec(compile(source.read_text(encoding="utf-8"), str(source), "exec"))
