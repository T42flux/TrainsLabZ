"""Integrate the first independently reproduced Driver and Surveyor bug fixes."""

for supplier_name in (
    "driver_audio_zero_step98.py",
    "driver_named_target_train_admission98.py",
    "driver_industry_runaround_admission98.py",
    "r643_surveyor_origin_reset98.py",
    "r643_surveyor_origin_shortcut98.py",
):
    supplier_path = patch_path.with_name(supplier_name)
    exec(compile(supplier_path.read_text(encoding="utf-8"), str(supplier_path), "exec"))
