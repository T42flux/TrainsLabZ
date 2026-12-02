"""Dispatch raw rigid scenery from both source transports to the portable package owner."""

owner = "ClassicSourceImports98.cs"
edit(owner, "supported Classic grounds and consists", "supported Classic scenery, grounds and consists")
edit(owner, 'return kind is "groundtexture" or "consist" ? kind :',
     'return kind is "groundtexture" or "consist" or "scenery" ? kind :')
edit(owner, "var key = ClassicSourceGroundTextures98.ValidateOwnerMetadata(configName, config);",
     "var key = ValidateCompanionOwner(kind, configName, config);")
edit(owner, "batch.AddGround(ClassicSourceGroundTextures98.ConvertOwner(source, key, null, cancellation));",
     "batch.AddPrepared(ConvertCompanionOwner(kind, source, key, null, cancellation));")
edit(owner, "internal void AddGround(ClassicSourceGroundTextures98.Package asset)",
     "internal void AddPrepared(ClassicSourceGroundTextures98.Package asset)")
edit(owner, "    private static string SourcePath(string path)", '''    private static SurveyorNativeKuid ValidateCompanionOwner(string kind, string configName, byte[] config) =>
        kind switch
        {
            "scenery" => ClassicStaticScenery98.ValidateOwnerMetadata(configName, config),
            "groundtexture" => ClassicSourceGroundTextures98.ValidateOwnerMetadata(configName, config),
            _ => throw new InvalidDataException("Unsupported Classic source kind: " + kind)
        };

    private static ClassicSourceGroundTextures98.Package ConvertCompanionOwner(string kind,
        Dictionary<string, byte[]> files, SurveyorNativeKuid key, string? downloadStationId, CancellationToken cancellation) =>
        kind switch
        {
            "scenery" => ClassicStaticScenery98.ConvertOwner(files, key, downloadStationId, cancellation),
            "groundtexture" => ClassicSourceGroundTextures98.ConvertOwner(files, key, downloadStationId, cancellation),
            _ => throw new InvalidDataException("Unsupported Classic source kind: " + kind)
        };

    private static string SourcePath(string path)''')

owner = "ClassicSourceImports98.Cdp.cs"
edit(owner, '''            if (ReadKind("config.chump", config) != "consist")
                throw new InvalidDataException("A Classic ground texture requires its companion files.");''',
     '''            string kind = ReadKind("config.chump", config);
            if (kind != "consist")
                throw new InvalidDataException($"Select the Classic {kind} folder or CDP with its companion files.");''')
edit(owner, '        if (ReadKind(name, bytes) == "consist")',
     '''        string kind = ReadKind(name, bytes);
        if (kind == "consist")''')
edit(owner, "var key = ClassicSourceGroundTextures98.ValidateOwnerMetadata(name, bytes);",
     "var key = ValidateCompanionOwner(kind, name, bytes);")
edit(owner, '"Classic CDP ground texture requires an LZSS file bank."',
     '$"Classic CDP {kind} requires an LZSS file bank."')
edit(owner, "batch.AddGround(ClassicSourceGroundTextures98.ConvertOwner(input, key, downloadStationId, cancellation));",
     "batch.AddPrepared(ConvertCompanionOwner(kind, input, key, downloadStationId, cancellation));")

edit("TrainzLabWindow.Browser93.cs", "Copy Classic paint, consist sources or prepared content here, then restart TrainzLab.",
     "Copy Classic scenery, paint, consists or prepared content here, then restart TrainzLab.")
