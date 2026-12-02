"""Keep authenticated missing scenery visible through the editor save lifecycle."""

for supplier in (
    "playtest_missing_placed_scenery_reopen98.py",
    "playtest_missing_placed_scenery_ledger98.py",
    "playtest_missing_placed_scenery_batch98.py",
):
    source = patch_path.with_name(supplier)
    exec(compile(source.read_text(encoding="utf-8"), str(source), "exec"))
