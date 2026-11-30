"""Admit the exact multipart Northbay junction modes and primary contacts."""

add("NorthbayJunctionScene98.cs")

edit("NativeMapNameSource.External98.cs",
    '''        var result = new NativeMapNameSource { SourceHashes = verifiedMembers };''',
    '''        NorthbayJunctionScene98.AddSourceHashes(directory, map.RootElement, verifiedMembers);
        var result = new NativeMapNameSource { SourceHashes = verifiedMembers };''')

edit("NorthbayBufferSignals98.cs",
    '''        return (FileName, ManifestSha256);''',
    '''        return (FileName, NorthbayJunctionScene98.IsVerified(mapDirectory)
            ? NorthbayJunctionScene98.SignalSha256 : ManifestSha256);''')

edit("NativeJunctionVisualCatalogue89.cs",
    '''        var result=new Dictionary<int,NativeJunctionVisualDefinition89>();
        foreach(var record in scenery.RootElement.GetProperty("records").EnumerateArray())''',
    '''        var result=new Dictionary<int,NativeJunctionVisualDefinition89>();
        bool northbay = NorthbayJunctionScene98.IsVerified(directory);
        foreach(var record in scenery.RootElement.GetProperty("records").EnumerateArray())''')
edit("NativeJunctionVisualCatalogue89.cs",
    '''            if (record.TryGetProperty("manualModeMeshes98",out var manualModes))''',
    '''            if (record.TryGetProperty("sourceModeMeshes98", out var sourceModes))
            {
                int sourceOffset = record.GetProperty("recordOffset").GetInt32();
                if (!northbay || !NorthbayJunctionScene98.SupportsLegacyAsset(kuid) ||
                    !attached.TryGetValue((Bank(record), sourceOffset), out var sourceAttachment) ||
                    sourceAttachment.GetProperty("kuid").GetString() != kuid)
                    throw new InvalidDataException("A multipart Junction lacks its exact original source owner.");
                int[][] sourceMeshModes = sourceModes.EnumerateArray()
                    .Select(mode => mode.EnumerateArray().Select(part => part.GetInt32()).ToArray()).ToArray();
                int[] sourcePlacements = record.GetProperty("placementIndices").EnumerateArray()
                    .Select(part => part.GetInt32()).ToArray();
                if (sourceMeshModes.Length != 2 || sourcePlacements.Length != 5 ||
                    sourceMeshModes.Any(mode => mode.Length != sourcePlacements.Length))
                    throw new InvalidDataException("Original Northbay Junction mode parts differ.");
                uint actor = record.GetProperty("recordId").GetUInt32();
                uint handle = sourceAttachment.GetProperty("resolvedHandle").GetUInt32();
                float distance = sourceAttachment.GetProperty("resolvedDistance").GetSingle();
                bool forward = sourceAttachment.GetProperty("resolvedForward").GetBoolean();
                for (int i = 0; i < sourcePlacements.Length; i++)
                {
                    int part = sourcePlacements[i];
                    result.Add(part, new(actor, part, handle, distance, forward, [sourceMeshModes[0][i], sourceMeshModes[1][i]]));
                }
                continue;
            }
            if (record.TryGetProperty("manualModeMeshes98",out var manualModes))''')

edit("NativeJunctionContactSources83.cs",
    '''        using var document=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(assets.AssetsDir,"backend","junction-trigger-ranges83.json")));''',
    '''        string windowPath = NorthbayJunctionScene98.SelectWindowSource(assets.AssetsDir, directory);
        using var document=JsonDocument.Parse(File.ReadAllBytes(windowPath));''')
edit("NativeJunctionContactSources83.cs",
    '''        var aliases=names.Actors.Where(p=>p.Value.Family==NativeMapNameFamily.Junction)''',
    '''        bool northbay = assets.MapId == NorthbayFreeDrive98.MapId &&
            NorthbayJunctionScene98.OwnsSourceHashes(names.SourceHashes);
        var aliases=names.Actors.Where(p=>p.Value.Family==NativeMapNameFamily.Junction)''')
edit("NativeJunctionContactSources83.cs",
    '''            if(kuid is not("46415:28155" or "-1:100553")&&!approvedMotor)''',
    '''            if(kuid is not("46415:28155" or "-1:100553")&&!approvedMotor&&
                !(northbay && NorthbayJunctionScene98.SupportsLegacyAsset(kuid)))''')

edit("NativeAuthoredClassification.cs",
    '''    private readonly IReadOnlyDictionary<string, float>? bufferSpeeds;''',
    '''    private readonly IReadOnlyDictionary<string, float>? bufferSpeeds;
    private readonly bool northbayJunctions;''')
edit("NativeAuthoredClassification.cs",
    '''        IReadOnlyDictionary<string, float>? bufferSpeeds)
    {
        this.assetMeshes = assetMeshes ?? throw new ArgumentNullException(nameof(assetMeshes));
        this.bufferSpeeds = bufferSpeeds;''',
    '''        IReadOnlyDictionary<string, float>? bufferSpeeds, bool northbayJunctions = false)
    {
        this.assetMeshes = assetMeshes ?? throw new ArgumentNullException(nameof(assetMeshes));
        this.bufferSpeeds = bufferSpeeds;
        this.northbayJunctions = northbayJunctions;''')
edit("NativeAuthoredClassification.cs",
    '''        if(actor.Kind=="junction"&&actor.Class=="Junction"&&(actor.ClassificationAsset922??actor.AssetKuid) is "46415:28155" or "-1:100553")return actor.DetachedJunction?JunctionWord&~0x24000UL:JunctionWord;''',
    '''        if (actor.Kind == "junction" && actor.Class == "Junction" &&
            ((actor.ClassificationAsset922 ?? actor.AssetKuid) is "46415:28155" or "-1:100553" ||
             (northbayJunctions && NorthbayJunctionScene98.SupportsLegacyAsset(actor.AssetKuid))))
            return actor.DetachedJunction ? JunctionWord & ~0x24000UL : JunctionWord;''')
edit("NativeNormalSession.cs",
    '''            return new(original, NorthbayBufferSignals98.LoadBufferSpeeds(mapDir));''',
    '''            return new(original, NorthbayBufferSignals98.LoadBufferSpeeds(mapDir), NorthbayJunctionScene98.IsVerified(mapDir));''')
