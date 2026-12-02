"""Keep the original byte offset when a saved Classic actor is reframed for Driver."""

edit("NativeObsSceneProjection93.cs", '''                var row=node.DeepClone().AsObject();row["offset"]=owner.Actor.IdOffset+4;row["native_source_member"]=key.Member;row["native_source_id"]=key.Id;
                // point2''', '''                var row=node.DeepClone().AsObject();
                if (installedSignalAssets98?.RouteQuickDrive115 is not null && row["offset"] is { } originalOffset)
                    row["originalSourceOffset98"] = originalOffset.DeepClone();
                row["offset"]=owner.Actor.IdOffset+4;row["native_source_member"]=key.Member;row["native_source_id"]=key.Id;
                // point2''')

edit("Turntable.cs", '''            if (!hasOriginalTrack || offset != 340124 || row.GetProperty("recordId").GetUInt32() != 6539 ||
                deck.Handle''', '''            bool hasOriginalActor = offset == 340124;
            if (!hasOriginalActor && assets.HasVerifiedRouteOnlyPopulation98 && edited is not null &&
                row.TryGetProperty("originalSourceOffset98", out var sourceOffset) && sourceOffset.GetInt32() == 340124 &&
                row.TryGetProperty("native_source_member", out var sourceMember) && sourceMember.GetString() == "route/mapfile.obs" &&
                row.TryGetProperty("native_source_id", out var sourceId) && sourceId.GetUInt32() == 6539 &&
                edited.Obs.Actors.TryGetValue(new NativeDomainKey93("route/mapfile.obs", 6539), out var actor))
                hasOriginalActor = offset == actor.IdOffset + 4;
            if (!hasOriginalTrack || !hasOriginalActor || row.GetProperty("recordId").GetUInt32() != 6539 ||
                deck.Handle''')
