"""Save and reopen the first-save editor and publish its initial Driver tools context."""

for filename in (
    "northbay_first_save_checkpoint_r61598.py",
    "northbay_first_save_misc_publication_r61598.py",
):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
