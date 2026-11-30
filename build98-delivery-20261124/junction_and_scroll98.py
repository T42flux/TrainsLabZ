"""Join the multipart Northbay junction scene and compact dependency scrolling."""

for name in ("northbay_junction_scene98.py", "imported_content_short_scrollbar98.py"):
    supplier = patch_path.with_name(name)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
