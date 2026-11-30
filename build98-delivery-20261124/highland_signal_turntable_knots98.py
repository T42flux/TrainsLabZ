"""Share authenticated Highland outlet endpoint resolution with physical signal queries."""

edit("HighlandCompoundDriver98.cs",
    '''    // The original MapObject3 frame is retained in source_scenery and''',
    '''    internal static HashSet<uint> TurntableOutletKnots(SceneAssets assets, AuthoredRouteData route, JsonElement row)
    {
        var endpoints = new HashSet<uint>();
        foreach (var outlet in row.GetProperty("outlets").EnumerateArray())
        {
            if (assets.MapId == Map)
            {
                uint handle = outlet.GetProperty("handle").GetUInt32();
                if (!route.Links.TryGetValue(handle, out var link))
                    throw new InvalidDataException("Highland turntable outlet has no original link: " + handle);
                endpoints.Add(link.Start);
                endpoints.Add(link.End);
            }
            else
            {
                foreach (var knot in outlet.GetProperty("knots").EnumerateArray())
                    endpoints.Add(knot.GetUInt32());
            }
        }
        return endpoints;
    }

    // The original MapObject3 frame is retained in source_scenery and''')

edit("NativeDriverNavigationPlan83.cs",
    '''                var endpoints = new HashSet<uint>();
                foreach (var outlet in row.GetProperty("outlets").EnumerateArray())
                {
                    if (assets.MapId == HighlandCompoundDriver98.Map)
                    {
                        uint handle = outlet.GetProperty("handle").GetUInt32();
                        if (!source.Links.TryGetValue(handle, out var routeLink))
                            throw new InvalidDataException("Highland turntable outlet has no original link: " + handle);
                        endpoints.Add(routeLink.Start);
                        endpoints.Add(routeLink.End);
                    }
                    else
                    {
                        foreach (var knot in outlet.GetProperty("knots").EnumerateArray())
                            endpoints.Add(knot.GetUInt32());
                    }
                }''',
    '''                var endpoints = HighlandCompoundDriver98.TurntableOutletKnots(assets, source, row);''')

edit("TrainSim.NativeSignalQueries83.cs",
    '''        using var special=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(dir,"special_records.json")));''',
    '''        byte[] specialBytes = File.ReadAllBytes(Path.Combine(dir, "special_records.json"));
        HighlandCompoundDriver98.ValidateTableBank(assets, specialBytes);
        using var special=JsonDocument.Parse(specialBytes);''')

edit("TrainSim.NativeSignalQueries83.cs",
    '''            var endpoints=row.GetProperty("outlets").EnumerateArray().SelectMany(o=>o.GetProperty("knots").EnumerateArray().Select(k=>k.GetUInt32())).ToHashSet();''',
    '''            var endpoints = HighlandCompoundDriver98.TurntableOutletKnots(assets, route, row);''')
