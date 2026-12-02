"""Prepare supported static IM materials using the existing native image pipeline."""

add("ClassicSourceSceneryMaterials98.cs")

owner = "ClassicSourceGroundTextures98.cs"
edit(owner, "    private const int MaximumTextureBytes = 128 * MiB;",
     "    internal const int MaximumTextureBytes = 128 * MiB;")
edit(owner, """            using var output = new MemoryStream();
            new StbImageWriteSharp.ImageWriter().WritePng(image.Pixels, image.Width, image.Height,
                StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, output);
            byte[] png = output.ToArray();""", """            byte[] png = EncodePng(image);""")

edit(owner, "    private static Image ReadTexture(Dictionary<string, byte[]> files, string path)", """    // The prepared add-on schema carries a white swatch for authored untextured materials.
    internal static byte[] PrepareSceneryTexture(Dictionary<string, byte[]> files, string? member)
        => EncodePng(member is null ? new Image(1, 1, [255, 255, 255, 255], false) : ReadTexture(files, member));

    private static byte[] EncodePng(Image image)
    {
        using var output = new MemoryStream();
        new StbImageWriteSharp.ImageWriter().WritePng(image.Pixels, image.Width, image.Height,
            StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, output);
        return output.ToArray();
    }

    private static Image ReadTexture(Dictionary<string, byte[]> files, string path)""")

edit(owner, "    private static string ResolveRelative(string path, string parent)",
     "    internal static string ResolveRelative(string path, string parent)")
