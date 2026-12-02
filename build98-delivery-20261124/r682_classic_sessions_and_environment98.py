"""Keep an edited session's population and admit authored portable environment and signal data."""

for supplier in ("classic_edited_drive_population98.py", "prepared_route_world_environment98.py",
                 "local_signal_contact_catalogue98.py", "r680_empty_driver_menu_views98.py",
                 "r680_prepared_initial_product_queue98.py"):
    source = patch_path.parent / supplier
    exec(compile(source.read_bytes(), str(source), "exec"))
