"""Integrate scenery audio handling and the verified Driver UI and Doppler batch over r776."""

for name in ("importer98_a_r776.py", "claude_ui_doppler98.py"):
    source = patch_path.parent / name
    exec(compile(source.read_text(encoding="utf-8-sig"), str(source), "exec"))
