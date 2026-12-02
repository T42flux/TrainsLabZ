"""Draw edited Classic spline modules through the Driver's existing external LOD renderer."""

edit("NativeCompletionBindings93.cs", '''        foreach(var carried in packet.CarriedRenderOwners)
            if(!packet.Links.TryGetValue(carried.Key,out var parent)||carried.Value.Length==0||carried.Value.Any(h=>!parent.Children.Any(child=>child.Link==h)||!produced.Contains(h)&&!packet.ExternallyRendered.Contains(h)))
                throw new InvalidDataException("Current native carried render owner is incomplete.");
        if(packet.Links.Keys.Any(h=>!packet.HasPointLink97f11(h)&&!produced.Contains(h)&&!packet.ExternallyRendered.Contains(h)&&!packet.CarriedRenderOwners.ContainsKey(h)))''',
    '''        foreach(var carried in packet.CarriedRenderOwners)
            if(!packet.Links.TryGetValue(carried.Key,out var parent)||carried.Value.Length==0||carried.Value.Any(h=>!parent.Children.Any(child=>child.Link==h)||!produced.Contains(h)&&!packet.HasSeparateMesh98(h)))
                throw new InvalidDataException("Current native carried render owner is incomplete.");
        if(packet.Links.Keys.Any(h=>!packet.HasPointLink97f11(h)&&!produced.Contains(h)&&!packet.HasSeparateMesh98(h)&&!packet.CarriedRenderOwners.ContainsKey(h)))''')

edit("Scene.cs", '''        if (assets.ExternalSplineLod98 is not null)
            using (new LoadTiming("authored spline LOD projection"))
                ExternalSplineLodDraw = CreateExternalSplineLodDraw98(SplineBuilder.BuildExternalRouteLod98(assets));''',
    '''        if (assets.ExternalSplineLod98 is not null)
        {
            using var timing = new LoadTiming("authored spline LOD projection");
            if (assets.NativeCompletion93?.Geometry is { ExternalLodModules98: { } editedModules } editedSplines)
            {
                bool Visible(uint handle)
                {
                    if (assets.NativeRemainingPlan93 is not { } layers) return true;
                    var visited = new HashSet<uint>();
                    while (visited.Add(handle))
                    {
                        if (!layers.TrackVisible(handle)) return false;
                        if (!editedSplines.Source!.CompositeParents.TryGetValue(handle, out uint owner)) return true;
                        handle = owner;
                    }
                    throw new InvalidDataException("Current external spline render ownership cycles.");
                }
                var visible = editedModules.Where(row => row.Value.Length != 0 && Visible(row.Key) &&
                        (!assets.SplineAssets.TryGetValue(editedSplines.Links[row.Key].Kuid, out var style) || EditorLoad94 || !style.InvisibleInDriver98))
                    .OrderBy(row => editedSplines.Links[row.Key].RecordOffset).SelectMany(row => row.Value);
                ExternalSplineLodDraw = CreateExternalSplineLodDraw98(visible);
            }
            else ExternalSplineLodDraw = CreateExternalSplineLodDraw98(SplineBuilder.BuildExternalRouteLod98(assets));
        }''')
