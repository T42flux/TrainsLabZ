"""Admit the original Northbay 2Ost search policy in the ordinary navigation loader."""

add("NorthbayTrackNavigation98.cs")

edit("NativeRouteContent111.cs",
    '''        var source=SignalSource(map,mapDirectory);
        return source.File=="default-signal-admission83-british-builtin.json"''',
    '''        var source=SignalSource(map,mapDirectory);
        if (map == NorthbayFreeDrive98.MapId)
            return (NorthbayTrackNavigation98.FileName, NorthbayTrackNavigation98.ManifestSha256);
        return source.File=="default-signal-admission83-british-builtin.json"''')

edit("NativeTrackNavigationInputs.cs",
    '''        string expected=root.GetProperty("maps").GetProperty(assets.MapId).GetProperty("attachmentSha256").GetString()!;''',
    '''        var map = root.GetProperty("maps").GetProperty(assets.MapId);
        string expected=map.GetProperty("attachmentSha256").GetString()!;''')

edit("NativeTrackNavigationInputs.cs",
    '''        using var source=JsonDocument.Parse(attachmentBytes);var rows=new List<(string Kuid,uint Handle,float Distance,bool Forward,bool Limit)>();
        var route=assets.AuthoredRoute??throw new InvalidDataException("Direction policy requires original authored geometry.");''',
    '''        var route=assets.AuthoredRoute??throw new InvalidDataException("Direction policy requires original authored geometry.");
        if (assets.MapId == NorthbayFreeDrive98.MapId)
        {
            var northbay = NorthbayTrackNavigation98.Read(assets, route, root, map);
            return new(northbay.Markers, northbay.Placements);
        }
        using var source=JsonDocument.Parse(attachmentBytes);var rows=new List<(string Kuid,uint Handle,float Distance,bool Forward,bool Limit)>();''')
