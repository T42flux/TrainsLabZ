"""Use the verified original rail and spline owners when only the map train or layer labels changed."""

edit("NativeDomainBundle93.cs", '''    /// <summary>build97-fix10: the live editor graph lists the same records in creation order;''', '''    internal void UseUnchangedRouteTrack98()
    {
        const string route = "route/mapfile.trk", profile = "session/profile.trk";
        var session = new Surveyor.Native.SurveyorNativeTrack(files[profile]);
        if (files.ContainsKey("session/profile.dat") || OriginalHashes[route] != Hashes[route] ||
            OriginalHashes[profile] != Hashes[profile] || session.RawLinks.Count != 0 || session.RawKnots.Count != 0)
            throw new InvalidDataException("The original route track cannot represent a changed or nonempty session network.");
        combinedTrack = (byte[])files[route].Clone();
    }

    /// <summary>build97-fix10: the live editor graph lists the same records in creation order;''')

edit("TrainzLabWindow.RouteOnlyPlaytest98.cs", '''            RequireRouteOnlyBoardSource98(assets, native, baseline, current, document.SourceSha256);
            return new NativeTopologySceneConsumer93(native).Prepare(assets);''', '''            RequireRouteOnlyBoardSource98(assets, native, baseline, current, document.SourceSha256);
            if (native.Remaining93 is { } remaining && native.Snapshot.ChangedMembers.All(member =>
                    member == "route/mapfile.trc" || native.Snapshot.LayerMetadata?.CurrentSha256.ContainsKey(member) == true))
            {
                remaining.Source.UseUnchangedRouteTrack98();
                var binding = NativeSourceSplineGeometry.RequireCurrentSourceBinding93(assets);
                string sound = Path.Combine(assets.AssetsDir, "sounds", "scenery", NativeRouteContent111.SceneryFile(assets.MapId));
                return remaining.PrepareScene93(assets, assets, binding, sound);
            }
            return new NativeTopologySceneConsumer93(native).Prepare(assets);''')
