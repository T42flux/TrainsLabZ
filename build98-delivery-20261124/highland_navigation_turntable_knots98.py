"""Resolve Highland navigation's turntable outlets from their authenticated native handles."""

edit("NativeDriverNavigationPlan83.cs",
    '''        using(var special=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory,"special_records.json"))))
            foreach(var row in special.RootElement.EnumerateArray())''',
    '''        byte[] specialBytes = File.ReadAllBytes(Path.Combine(directory, "special_records.json"));
        HighlandCompoundDriver98.ValidateTableBank(assets, specialBytes);
        using(var special=JsonDocument.Parse(specialBytes))
            foreach(var row in special.RootElement.EnumerateArray())''')
edit("NativeDriverNavigationPlan83.cs",
    '''                var endpoints=row.GetProperty("outlets").EnumerateArray().SelectMany(outlet=>outlet.GetProperty("knots").EnumerateArray().Select(v=>v.GetUInt32())).ToHashSet();''',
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
                }''')
