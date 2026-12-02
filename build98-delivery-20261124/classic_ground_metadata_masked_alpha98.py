"""Bind documented Classic ground metadata and the shared masked texture mode."""

GROUND = "ClassicSourceGroundTextures98.cs"

edit(GROUND, '''        "kuid-table", "optional-kuid-table", "obsolete-table", "texture", "texture-variants",
''', '''        "kuid-table", "optional-kuid-table", "obsolete-table", "texture", "texture-variants",
        "name", "thumbnail", "region", "rgb",
''')

edit(GROUND, '''        RequireEligible(config);
        _ = Dependencies(config, "kuid-table");''', '''        RequireEligible(config);
        _ = ReadLegacyGround(config);
        _ = Dependencies(config, "kuid-table");''')

edit(GROUND, '''            string name = FirstText(config, "username", "asset-filename") ?? key.ToString();''', '''            var (region, minimapRgb) = ReadLegacyGround(config);
            string name = FirstText(config, "username", "asset-filename") ?? Text(config, "name") ?? key.ToString();''')

edit(GROUND, '''            if (source.DownloadStationId is { } dsid) description.Add("downloadStationId", dsid);
''', '''            if (region is not null || minimapRgb is not null)
            {
                var groundMetadata = new Dictionary<string, object>();
                if (region is not null) groundMetadata.Add("region", region);
                if (minimapRgb is not null) groundMetadata.Add("minimapRgb", minimapRgb);
                description.Add("classicGround", groundMetadata);
            }
            if (source.DownloadStationId is { } dsid) description.Add("downloadStationId", dsid);
''')

edit(GROUND, '''    private static string GroundBinding(Dictionary<string, object> config, Dictionary<string, byte[]> files)
''', '''    private static (string? Region, float[]? MinimapRgb) ReadLegacyGround(Dictionary<string, object> config)
    {
        _ = Text(config, "name");
        _ = Text(config, "thumbnail");
        string? region = Text(config, "region");
        if (region is not null) RequireLegacyGroundRegion98(region);
        if (!config.TryGetValue("rgb", out var value)) return (region, null);

        float[] rgb = value switch
        {
            float[] numbers => numbers,
            string text => text.Split(',').Select(component =>
                double.TryParse(component, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out double number) && number is >= 0 and <= 255
                    ? (float)number : float.NaN).ToArray(),
            _ => [],
        };
        RequireLegacyGroundRgb98(rgb);
        return (region, rgb);
    }

    internal static void RequireLegacyGroundRegion98(string? region)
    {
        if (string.IsNullOrWhiteSpace(region) || Utf8.GetByteCount(region) > 512 || region.Any(char.IsControl))
            throw new InvalidDataException("Invalid Classic ground texture region.");
    }

    internal static void RequireLegacyGroundRgb98(float[] rgb)
    {
        if (rgb.Length != 3 || rgb.Any(channel => !(channel is >= 0 and <= 255)))
            throw new InvalidDataException("Classic ground texture rgb needs three components in 0–255.");
    }

    private static string GroundBinding(Dictionary<string, object> config, Dictionary<string, byte[]> files)
''')

edit("ClassicSourceGroundTextureInput98.cs", '''                2 when field.Value.Length == 4 => BinaryPrimitives.ReadSingleLittleEndian(field.Value),''', '''                2 when field.Value.Length == 4 => BinaryPrimitives.ReadSingleLittleEndian(field.Value),
                1 or 2 when depth == 0 && name == "rgb" && field.Value.Length == 12 =>
                    new float[] { RgbComponent(field, 0), RgbComponent(field, 4), RgbComponent(field, 8) },''')

edit("ClassicSourceGroundTextureInput98.cs", '''    internal static Dictionary<string, object> TextConfig(byte[] bytes)
''', '''    private static float RgbComponent(SurveyorNativeConfigField field, int offset) => field.Kind == 2
        ? BinaryPrimitives.ReadSingleLittleEndian(field.Value.AsSpan(offset))
        : BinaryPrimitives.ReadInt32LittleEndian(field.Value.AsSpan(offset));

    internal static Dictionary<string, object> TextConfig(byte[] bytes)
''')

edit("ClassicSourceGroundTextureInput98.cs", '''("trackoffsets" or "trackdirections" or "chunky_info")''', '''("trackoffsets" or "trackdirections" or "chunky_info" or "rgb")''')

edit(GROUND, '''        if (settings.Remove("AlphaHint", out string? alphaHint) &&
            !string.Equals(alphaHint, alpha is null ? "opaque" : "semitransparent", StringComparison.OrdinalIgnoreCase))''', '''        settings.Remove("AlphaHint", out string? alphaHint);
        bool masked = string.Equals(alphaHint, "masked", StringComparison.OrdinalIgnoreCase);
        if (alphaHint is not null && !masked &&
            !string.Equals(alphaHint, alpha is null ? "opaque" : "semitransparent", StringComparison.OrdinalIgnoreCase))''')

edit(GROUND, '''            image.Pixels[offset + 3] = mask is null ? (byte)255 : mask.HasAlpha ? mask.Pixels[offset + 3] :
                (byte)((19595 * mask.Pixels[offset] + 38470 * mask.Pixels[offset + 1] +
                    7471 * mask.Pixels[offset + 2] + 32768) >> 16);''', '''            byte coverage = mask is null ? (byte)255 : mask.HasAlpha ? mask.Pixels[offset + 3] :
                (byte)((19595 * mask.Pixels[offset] + 38470 * mask.Pixels[offset + 1] +
                    7471 * mask.Pixels[offset + 2] + 32768) >> 16);
            image.Pixels[offset + 3] = masked ? (coverage >= 128 ? (byte)255 : (byte)0) : coverage;''')

edit("LocalKuidAddons98.cs", '''    internal readonly Dictionary<SurveyorNativeKuid, string> GroundNames = new();''', '''    internal readonly Dictionary<SurveyorNativeKuid, string> GroundNames = new();
    internal readonly Dictionary<SurveyorNativeKuid, (string? Region, OpenTK.Mathematics.Vector3? Minimap)> ClassicGround98 = new();''')

edit("LocalKuidAddons98.cs", '''            loaded.Ground.Add(key, new(key.ToString(), texture, materials.Count, key.Content, key.PackedUser));''', '''            if (row.TryGetProperty("classicGround", out var authoredGround))
            {
                if (authoredGround.ValueKind != JsonValueKind.Object)
                    throw new InvalidDataException("Invalid prepared Classic ground metadata.");
                string? region = null;
                OpenTK.Mathematics.Vector3? minimap = null;
                foreach (var field in authoredGround.EnumerateObject())
                {
                    switch (field.Name)
                    {
                        case "region" when region is null && field.Value.ValueKind == JsonValueKind.String:
                            region = field.Value.GetString();
                            ClassicSourceGroundTextures98.RequireLegacyGroundRegion98(region);
                            break;
                        case "minimapRgb" when minimap is null && field.Value.ValueKind == JsonValueKind.Array &&
                            field.Value.GetArrayLength() == 3:
                            float[] channels = field.Value.EnumerateArray().Select(value =>
                                value.ValueKind == JsonValueKind.Number && value.TryGetSingle(out float channel) ? channel : float.NaN).ToArray();
                            ClassicSourceGroundTextures98.RequireLegacyGroundRgb98(channels);
                            minimap = new OpenTK.Mathematics.Vector3(channels[0], channels[1], channels[2]) / 255f;
                            break;
                        default:
                            throw new InvalidDataException("Invalid prepared Classic ground field: " + field.Name);
                    }
                }
                loaded.ClassicGround98.Add(key, (region, minimap));
            }
            loaded.Ground.Add(key, new(key.ToString(), texture, materials.Count, key.Content, key.PackedUser));''')

edit("SurveyorEditorSession.cs", '''internal string? LocalGroundName98(SurveyorNativeKuid key)=>_actualScene18.Assets.LocalAddons98.GroundNames.GetValueOrDefault(key);''', '''internal string? LocalGroundName98(SurveyorNativeKuid key)=>_actualScene18.Assets.LocalAddons98.GroundNames.GetValueOrDefault(key);
internal string? LocalGroundRegion98(SurveyorNativeKuid key)=>_actualScene18.Assets.LocalAddons98.ClassicGround98.GetValueOrDefault(key).Region;''')

edit("TrainzLabWindow.SurveyorMinimap96.cs", '''        if (key is not { } k) return SvDefaultGround96;
        if (_svGroundColours96.TryGetValue(k, out var colour)) return colour;''', '''        if (key is not { } k) return SvDefaultGround96;
        if (_scene?.Assets.LocalAddons98.ClassicGround98.GetValueOrDefault(k).Minimap is { } authoredColour)
            return authoredColour;
        if (_svGroundColours96.TryGetValue(k, out var colour)) return colour;''')

edit("SurveyorEditorDesktop.Original93.cs", '''    private void LayoutPaintGrid94(SurveyorOriginalElement93 e,float x,float y,Visual93 visual,Hit93 hit)
    {
        var keys=_editor.GroundPalette18.Where(k=>!FilterApplied96||Search.Length==0||GroundName96(k).Contains(Search,StringComparison.OrdinalIgnoreCase)||k.ToString().Contains(Search,StringComparison.OrdinalIgnoreCase))
            .Where(k=>!FilterApplied96||_advancedCriteria98.Count==0||AcceptAdvancedFilter98(k.ToString(),GroundName96(k)))
            .Where(k=>_paintCatalogueQuery98.Length==0||GroundName96(k).Contains(_paintCatalogueQuery98,StringComparison.OrdinalIgnoreCase)).ToArray();''', '''    private bool PaintTextMatches98(SurveyorNativeKuid key, string query) =>
        query.Length == 0 || GroundName96(key).Contains(query, StringComparison.OrdinalIgnoreCase) ||
        _editor.LocalGroundRegion98(key)?.Contains(query, StringComparison.OrdinalIgnoreCase) == true;

    private void LayoutPaintGrid94(SurveyorOriginalElement93 e,float x,float y,Visual93 visual,Hit93 hit)
    {
        var keys=_editor.GroundPalette18.Where(k=>!FilterApplied96||PaintTextMatches98(k, Search)||k.ToString().Contains(Search,StringComparison.OrdinalIgnoreCase))
            .Where(k=>!FilterApplied96||_advancedCriteria98.Count==0||AcceptAdvancedFilter98(k.ToString(),GroundName96(k)))
            .Where(k=>PaintTextMatches98(k, _paintCatalogueQuery98)).ToArray();''')
