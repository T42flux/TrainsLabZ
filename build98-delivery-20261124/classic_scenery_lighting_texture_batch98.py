"""Compose portable scenery lighting and the shared ground/scenery texture decoder."""
for filename in ("classic_scenery_lighting98.py", "classic_source_baked_textures98.py"):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))

edit("ClassicSourceSceneryMaterials98.cs",
     "ClassicSourceGroundTextures98.PrepareSceneryTexture(members, path.Length == 0 ? null : path)",
     "ClassicSourceGroundTextures98.PrepareSceneryTexture(members, path.Length == 0 ? null : path, cancellation)")
