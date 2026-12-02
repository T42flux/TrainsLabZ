"""Use separate retained rule titles and keep a transiently blocked reimport request."""

for filename in (
    "northbay_first_save_editor_titles_r61698.py",
    "local_route_reimport_retry_r61598.py",
):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
