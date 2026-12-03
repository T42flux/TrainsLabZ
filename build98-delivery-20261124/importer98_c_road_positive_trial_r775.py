"""Trial ordinary positive-rate roads, moving Carz and their normal Driver receivers over r775."""

for name in ("importer98_c_road_pose_r774.py",
             "importer98_c_road_schedule_r775.py",
             "importer98_c_positive_road_r775.py",
             "importer98_c_road_route_catalogue_r775.py",
             "importer98_a_carz_publication_r774.py",
             "importer98_c_road_driver_sources_r775.py",
             "importer98_c_road_following_r775.py",
             "importer98_a_carz_sound_lifetime_r774.py",
             "importer98_a_carz_render_pose_r774.py",
             "importer98_a_carz_world_draw_r775.py"):
    source = patch_path.parent / name
    exec(compile(source.read_text(encoding="utf-8-sig"), str(source), "exec"))
