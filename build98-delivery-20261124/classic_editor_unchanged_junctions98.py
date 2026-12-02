"""Bind original junction records when an edited Classic scene keeps its admitted graph."""

edit("NativeJunctionController.cs", """        _=NativeEffectiveMetadata93.Require(assets);var current=NativeCompletionBindings93.Require(assets);
        if(!ReferenceEquals(route,current.Geometry.Source))throw new InvalidDataException("Current junction metadata borrowed another allocated source topology.");""",
    """        var plan = NativeEffectiveMetadata93.Require(assets);
        if (assets.NativeCompletion93 is null)
        {
            // The metadata-only Classic playtest already admitted the original
            // topology. Its route/session junction actors are unchanged.
            if (!ReferenceEquals(route, assets.AuthoredRoute) || !assets.HasVerifiedRouteOnlyPopulation98 ||
                new[] { "route/mapfile.trk", "session/profile.trk", "route/mapfile.obs", "session/profile.obs" }
                    .Any(member => plan.Source.OriginalHashes[member] != plan.Source.Hashes[member]))
                throw new InvalidDataException("The edited scene requires its completed junction topology.");
            return Load(NativeEffectiveMetadata93.DirectoryFor(assets), route);
        }
        var current = NativeCompletionBindings93.Require(assets);
        if(!ReferenceEquals(route,current.Geometry.Source))throw new InvalidDataException("Current junction metadata borrowed another allocated source topology.");""")
