"""Integrate passive vehicle intake, rail buffers and exact imported spline styles."""

for filename in (
    "classic_source_passive_vehicles98.py",
    "prepared_passive_wagon_audio_absence98.py",
    "classic_imported_rail_packed_style98.py",
    "classic_local_rail_buffers98.py",
):
    supplier = patch_path.with_name(filename)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
