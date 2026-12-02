"""Decode the supported Classic FT2E v8 texture bank shared by raw scenery and ground."""

add("ClassicSourceBakedTexture98.cs")
owner = "ClassicSourceGroundTextures98.cs"
edit(owner, "var image = ReadTexture(files, primary);", "var image = ReadTexture(files, primary, cancellation);")
edit(owner, '''    internal static byte[] PrepareSceneryTexture(Dictionary<string, byte[]> files, string? member)
        => EncodePng(member is null ? new Image(1, 1, [255, 255, 255, 255], false) : ReadTexture(files, member));''',
    '''    internal static byte[] PrepareSceneryTexture(Dictionary<string, byte[]> files, string? member,
        CancellationToken cancellation = default)
        => EncodePng(member is null ? new Image(1, 1, [255, 255, 255, 255], false) : ReadTexture(files, member, cancellation));''')
edit(owner, '''    private static Image ReadTexture(Dictionary<string, byte[]> files, string path)
    {
        if (path.EndsWith(".texture", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Baked Classic .texture banks require a native decoder for their encoded format.");''',
    '''    private static Image ReadTexture(Dictionary<string, byte[]> files, string path, CancellationToken cancellation)
    {
        if (path.EndsWith(".texture", StringComparison.OrdinalIgnoreCase))
            return DecodeBakedTexture(path, files[path], cancellation);''')
