"""Wire native Classic ground and consist conversion into the existing asset intake."""

for filename in ("classic_source_imports98.py", "classic_cdp_huffman98.py",
                 "classic_source_imports_huffman98.py", "windows_classic_sources98.py"):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
