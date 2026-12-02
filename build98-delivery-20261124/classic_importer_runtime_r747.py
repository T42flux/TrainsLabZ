"""Admit proven optional Classic records and validate physical dependency identities."""

for name in (
    "classic_empty_organisation98.py",
    "classic_empty_mesh_neighbors98.py",
    "classic_electric_bogey_providers98.py",
    "classic_fixed_track_scene_identity98.py",
):
    supplier = patch_path.parent / name
    exec(compile(supplier.read_text(encoding="utf-8-sig"), str(supplier), "exec"))
