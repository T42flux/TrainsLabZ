"""Resolve a legacy integer content field only under its declared containing KUID."""

owner = "ClassicSourceConsists98.cs"
edit(owner, '''    private static void RequireIdentity(Match owner, SurveyorNativeKuid key)
    {''', '''    internal static SurveyorNativeKuid? FolderOwnerKey(string folder)
    {
        string leaf = folder[(folder.LastIndexOf('/') + 1)..];
        var match = FolderIdentity.Match(leaf);
        return match.Success ? DeclaredOwnerKey(match) : null;
    }

    internal static SurveyorNativeKuid ArchiveOwnerKey(string owner)
    {
        if (owner.StartsWith('<') && owner.EndsWith('>')) owner = owner[1..^1];
        return DeclaredOwnerKey(ArchiveIdentity.Match(owner));
    }

    private static SurveyorNativeKuid DeclaredOwnerKey(Match owner)
    {''')
edit(owner, '''        var declared = AssetLoader.ImportedContentKey98(
            owner.Groups[2].Value.Replace('_', '-') + ":" + owner.Groups[3].Value + ":" + revision);
        if (declared != key''', '''        return AssetLoader.ImportedContentKey98(
            owner.Groups[2].Value.Replace('_', '-') + ":" + owner.Groups[3].Value + ":" + revision);
    }

    private static void RequireIdentity(Match owner, SurveyorNativeKuid key)
    {
        var declared = DeclaredOwnerKey(owner);
        if (declared != key''')

owner = "ClassicSourceGroundTextureInput98.cs"
edit(owner, "    private static SurveyorNativeKuid Kuid(object? value)", '''    internal static SurveyorNativeKuid OwnerKuid(object? value, SurveyorNativeKuid? container)
    {
        if (value is not int content) return Kuid(value);
        if (content < 0 || container is not { } key || key.Content != (uint)content)
            throw new InvalidDataException("Classic integer asset identity requires its matching containing KUID.");
        return NormalizeKey(key);
    }

    private static SurveyorNativeKuid Kuid(object? value)''')

owner = "ClassicSourceGroundTextures98.cs"
edit(owner, '''internal static SurveyorNativeKuid ValidateOwnerMetadata(string configName, byte[] bytes)''',
     '''internal static SurveyorNativeKuid ValidateOwnerMetadata(string configName, byte[] bytes, SurveyorNativeKuid? expected = null)''')
edit(owner, '''        return Kuid(config.GetValueOrDefault("kuid"));''',
     '''        return OwnerKuid(config.GetValueOrDefault("kuid"), expected);''')
edit(owner, '''            var key = Kuid(config.GetValueOrDefault("kuid"));''',
     '''            var key = OwnerKuid(config.GetValueOrDefault("kuid"), source.Expected);''')

owner = "ClassicStaticScenery98.cs"
edit(owner, '''ValidateOwnerMetadata(string configName, byte[] bytes) =>
        ClassicSourceGroundTextures98.RawScenery.ReadOwner(configName, bytes).Key;''',
     '''ValidateOwnerMetadata(string configName, byte[] bytes, SurveyorNativeKuid? expected = null) =>
        ClassicSourceGroundTextures98.RawScenery.ReadOwner(configName, bytes, expected).Key;''')
edit(owner, '''internal static Owner ReadOwner(string configName, byte[] bytes)''',
     '''internal static Owner ReadOwner(string configName, byte[] bytes, SurveyorNativeKuid? expected = null)''')
edit(owner, '''var key = Kuid(config.GetValueOrDefault("kuid"));''',
     '''var key = OwnerKuid(config.GetValueOrDefault("kuid"), expected);''')
edit(owner, '''ReadOwner("config.chump", binary) :''', '''ReadOwner("config.chump", binary, expected) :''')
edit(owner, '''ReadOwner("config.txt", text) :''', '''ReadOwner("config.txt", text, expected) :''')

owner = "ClassicSourceImports98.cs"
edit(owner, "var key = ValidateCompanionOwner(kind, configName, config);",
     "var key = ValidateCompanionOwner(kind, configName, config, ClassicSourceConsists98.FolderOwnerKey(owner));")
edit(owner, "ValidateCompanionOwner(string kind, string configName, byte[] config) =>",
     "ValidateCompanionOwner(string kind, string configName, byte[] config, SurveyorNativeKuid? expected) =>")
edit(owner, '"groundtexture" => ClassicSourceGroundTextures98.ValidateOwnerMetadata(configName, config),',
     '"groundtexture" => ClassicSourceGroundTextures98.ValidateOwnerMetadata(configName, config, expected),')
edit(owner, '"scenery" => ClassicStaticScenery98.ValidateOwnerMetadata(configName, config),',
     '"scenery" => ClassicStaticScenery98.ValidateOwnerMetadata(configName, config, expected),')

edit("ClassicSourceImports98.Cdp.cs", "var key = ValidateCompanionOwner(kind, name, bytes);",
     "var key = ValidateCompanionOwner(kind, name, bytes, ClassicSourceConsists98.ArchiveOwnerKey(owner));")
