using System.Text.Json;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal sealed record PreparedVehicleNumbers98(
    IReadOnlyDictionary<int, PreparedVehicleNumbers98.Surface> Surfaces, TextureImage?[][] Fonts)
{
    internal readonly record struct Surface(int Position, int Font);

    // The retained original mobile blank-rn image decodes to 16 x 16 white with zero alpha.
    private static readonly TextureImage Blank = new()
    {
        Path = "Driver/blank-rn.texture", Width = 16, Height = 16, Rgba = BlankPixels(), HasAlpha = true
    };

    private static byte[] BlankPixels()
    {
        var pixels = new byte[16 * 16 * 4];
        for (int i = 0; i < pixels.Length; i += 4)
            pixels[i] = pixels[i + 1] = pixels[i + 2] = 255;
        return pixels;
    }

    internal TextureImage TextureFor(Surface surface, string number)
    {
        // Original ANG1 0x523edc reads the rightmost six characters of the running number.
        int index = number.Length - 6 + surface.Position - 1;
        int digit = index < 0 ? -1 : number[index] - '0';
        return digit is >= 0 and <= 9 ? Fonts[surface.Font][digit] ?? Blank : Blank;
    }

    internal static Surface? Match(string reference, int fontCount)
    {
        string leaf = reference.Replace('\\', '/').Split('/')[^1].ToLowerInvariant();
        if (!leaf.StartsWith("digit_", StringComparison.Ordinal) ||
            !leaf.EndsWith(".texture", StringComparison.Ordinal)) return null;
        var slot = leaf.AsSpan(6, leaf.Length - 14);
        if (slot.Length is < 1 or > 2 || slot[0] is < '1' or > '6' ||
            slot.Length == 2 && (slot[1] is < 'a' or > 'e')) return null;
        int font = slot.Length == 1 ? 0 : slot[1] - 'a';
        if (font >= fontCount || (slot.Length == 1) != (fontCount == 1))
            throw new InvalidDataException("Classic TrainCar number surface differs from the authored font count: " + leaf);
        return new(slot[0] - '0', font);
    }

    internal static PreparedVehicleNumbers98? Read(string directory, JsonElement row, SurveyorNativeConfig config,
        List<MeshData> meshes, int meshBase)
    {
        float declared = PreparedElectricVehicle98.Number(config, "fonts", -1f);
        if (declared is -1 or 0) return null;
        if (declared is < 1 or > 5 || declared != (int)declared)
            throw new InvalidDataException("Invalid Classic TrainCar font count.");
        int count = (int)declared;
        string? fontPath = config.Fields.Any(field => field.Name == "fonts-path") ? config.ReadText("fonts-path") : null;
        if (string.IsNullOrEmpty(fontPath) && PreparedElectricVehicle98.Number(config, "trainz-build", 0f) < 2.5f)
            fontPath = config.ReadText("asset-filename").ToLowerInvariant();
        if (string.IsNullOrEmpty(fontPath))
            throw new InvalidDataException("Classic TrainCar fonts lack an authored path.");
        string prefix = ClassicSourceGroundTextures98.ResolveRelative(fontPath, "");
        var glyphs = new TextureImage?[count][];
        var members = row.GetProperty("sources").GetProperty("body").GetProperty("members");
        long decodedBytes = 0;
        for (int font = 0; font < count; font++)
        {
            glyphs[font] = new TextureImage?[10];
            string suffix = count == 1 ? "" : ((char)('a' + font)).ToString();
            for (int digit = 0; digit < 10; digit++)
            {
                string path = FormattableString.Invariant($"{prefix}_alpha_numbers/alphanumber_{digit}{suffix}.tga");
                if (!members.TryGetProperty(path, out _)) continue;
                byte[] data = PreparedElectricVehicle98.ReadMember(directory, row, "body", path, 64 * 1024 * 1024);
                var image = ClassicSourceGroundTextures98.ReadVehicleNumberGlyph98(path, data);
                decodedBytes += image.Rgba.LongLength;
                if (decodedBytes > ClassicSourceGroundTextures98.MaximumTextureBytes)
                    throw new InvalidDataException("Classic TrainCar number bank exceeds the decoded texture limit.");
                glyphs[font][digit] = image;
            }
        }

        var surfaces = new Dictionary<int, Surface>();
        foreach (var level in row.GetProperty("bodyLevels").EnumerateArray())
        {
            string path = PreparedLocalVehicleStore98.Text(level, "source");
            byte[] data = PreparedElectricVehicle98.ReadMember(directory, row, "body", path, ClassicStaticIm98.MaximumMemberBytes);
            if (PreparedLocalVehicleStore98.Hash(data) != PreparedLocalVehicleStore98.Text(level, "sourceMeshSha256"))
                throw new InvalidDataException("Classic TrainCar number surfaces differ from the original body.");
            var original = ClassicStaticIm98.ReadBounded(data, path, ClassicStaticIm98.MaximumMemberBytes, default,
                lampAttachments: [], allowTangents: true, retainProgressive: true);
            var projected = level.GetProperty("parts");
            if (projected.GetArrayLength() != original.Length)
                throw new InvalidDataException("Classic TrainCar number body part count differs.");
            for (int i = 0; i < original.Length; i++)
            {
                var part = original[i];
                var surface = ClassicSourceSceneryMaterials98.ReadNumberSurface98(part.Material.Span, path, count);
                if (surface is null) continue;
                int meshId = projected[i].GetProperty("meshId").GetInt32();
                if ((uint)meshId >= (uint)meshes.Count ||
                    !part.Vertices.AsSpan().SequenceEqual(meshes[meshId].Vertices) ||
                    !part.Indices.AsSpan().SequenceEqual(meshes[meshId].Indices) ||
                    !surfaces.TryAdd(meshBase + meshId, surface.Value))
                    throw new InvalidDataException("Classic TrainCar number surface differs from its original body geometry.");
            }
        }
        if (surfaces.Count == 0)
            throw new InvalidDataException("Classic TrainCar fonts have no authored body digit surfaces.");
        return new(surfaces, glyphs);
    }
}
