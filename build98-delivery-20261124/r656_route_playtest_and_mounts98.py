"""Compose the next imported-route playtest candidate."""

for supplier in ("classic_installed_trackside_runtime98.py", "r654_classic_saved_formation98.py"):
    child = patch_path.with_name(supplier)
    exec(compile(child.read_text(encoding="utf-8"), str(child), "exec"))

edit("NativeRemainingSourceInput93.cs", '''        bool unchangedLegacyTrack = MapId == NativeRouteContent111.Rosworth &&
            new[] { "route/mapfile.trk", "session/profile.trk" }
                .All(member => Source.Hashes[member] == NativeDomainBytes93.Hash(original[member]));
        var unchangedLegacyHosts = !unchangedLegacyTrack && MapId == NativeRouteContent111.Rosworth''',
    '''        bool keepVerifiedLegacyMounts = RouteOnly98 || MapId == NativeRouteContent111.Rosworth;
        bool unchangedLegacyTrack = keepVerifiedLegacyMounts &&
            new[] { "route/mapfile.trk", "session/profile.trk" }
                .All(member => Source.Hashes[member] == NativeDomainBytes93.Hash(original[member]));
        var unchangedLegacyHosts = !unchangedLegacyTrack && keepVerifiedLegacyMounts''')
