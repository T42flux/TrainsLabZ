"""Admit parked Highland assets and prepared traincars through the normal importer."""

for name in ("highland_linked_cars98.py", "android_prepared_traincar98.py"):
    supplier = patch_path.with_name(name)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))

edit("AssetLoader.NorthbayScenery98.cs",
    '''            if (!(tag is "sbom" or "JBOm" || highland && tag == "tsom") ||''',
    '''            if (tag is not ("sbom" or "JBOm") ||''')
