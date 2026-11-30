"""Use the standard original industry and turntable owners for private Highland."""

add("HighlandCompoundDriver98.cs")

edit("NativeRouteContent111.cs",
    '''public static string CommodityFile(string map)=>map==NewRoute97f1?''',
    '''public static string CommodityFile(string map)=>map==HighlandCompoundDriver98.Map?HighlandCompoundDriver98.CommodityFile:map==NewRoute97f1?''')
edit("NativeRouteContent111.cs",
    '''public static string IndustryAttachmentFile922(string map,bool portals)=>map==Rosworth&&!portals?''',
    '''public static string IndustryAttachmentFile922(string map,bool portals)=>map==HighlandCompoundDriver98.Map&&!portals?HighlandCompoundDriver98.AttachmentFile:map==Rosworth&&!portals?''')
edit("NativeRouteContent111.cs",
    '''public static string IndustryAttachmentHash922(string map,bool portals)=>map==Rosworth&&!portals?''',
    '''public static string IndustryAttachmentHash922(string map,bool portals)=>map==HighlandCompoundDriver98.Map&&!portals?HighlandCompoundDriver98.AttachmentSha:map==Rosworth&&!portals?''')

edit("NativeIndustrySource83.cs",
    '''        internal string? NorthbayScriptUnavailable98 {get;init;}''',
    '''        internal string? NorthbayScriptUnavailable98 {get;init;}
        internal string? HighlandRuntimeUnavailable98 {get;init;}
        internal string? RuntimeUnavailable98=>HighlandRuntimeUnavailable98??NorthbayScriptUnavailable98;''')
edit("NativeIndustrySource83.cs",
    '''        using var catalog=JsonDocument.Parse(catalogRaw);using var attachments=JsonDocument.Parse(attachmentsRaw);''',
    '''        if (mapId == HighlandCompoundDriver98.Map)
            HighlandCompoundDriver98.ValidateIndustryBank(mapDirectory,catalogRaw);
        using var catalog=JsonDocument.Parse(catalogRaw);using var attachments=JsonDocument.Parse(attachmentsRaw);''')
edit("NativeIndustrySource83.cs",
    '''meshAttachments,triggers,row.GetProperty("properties").Clone(),config.Clone()){Tracks922=tracks.AsReadOnly()});''',
    '''meshAttachments,triggers,row.GetProperty("properties").Clone(),config.Clone())
            {
                Tracks922=tracks.AsReadOnly(),
                HighlandRuntimeUnavailable98=mapId==HighlandCompoundDriver98.Map?row.GetProperty("runtimeUnavailable98").GetString():null
            });''')

for file, anchor in (
    ("GslHost.InProcessIndustryLoading83.cs", "i.NorthbayScriptUnavailable98 is null"),
    ("GslHost.InProcessIndustryLoading83.cs", "owner.NorthbayScriptUnavailable98 is { } reason"),
    ("GslHost.InProcessIndustryCheckpoint83.cs", "industry.NorthbayScriptUnavailable98 is not null"),
    ("NativeIndustryLoading83.cs", "industry.NorthbayScriptUnavailable98 is not null"),
):
    edit(file, anchor, anchor.replace("NorthbayScriptUnavailable98", "RuntimeUnavailable98"))

edit("Turntable.cs",
    '''        using JsonDocument doc = JsonDocument.Parse(source);''',
    '''        HighlandCompoundDriver98.ValidateTableBank(assets,source);
        using JsonDocument doc = JsonDocument.Parse(source);''')
edit("NativeRouteResourceAcquisition.cs",
    '''        using var scenery = JsonDocument.Parse(NativeEffectiveMetadata93.Read(assets,dir,"source_scenery.json"));''',
    '''        byte[] sceneryBytes=NativeEffectiveMetadata93.Read(assets,dir,"source_scenery.json");
        using var scenery = JsonDocument.Parse(sceneryBytes);''')
edit("NativeRouteResourceAcquisition.cs",
    '''            .Where(r => r.GetProperty("tag").GetString() is "rCbo" or "bOtt")''',
    '''            .Where(r => (r.GetProperty("tag").GetString() is "rCbo" or "bOtt") &&
                !HighlandCompoundDriver98.IsDormantTable(assets,r,sceneryBytes))''')
