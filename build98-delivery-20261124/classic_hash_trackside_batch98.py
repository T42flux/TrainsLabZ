"""Integrate loose hash-folder preflight, surveyor buffers and authored map roster validation."""

for supplier in (
    "classic_hash_folder_preflight98.py",
    "classic_folder_preparation_hint98.py",
    "classic_surveyor_only_buffers98.py",
    "classic_authored_map_roster98.py",
):
    source = patch_path.parent / supplier
    exec(compile(source.read_text(encoding="utf-8"), str(source), "exec"))
