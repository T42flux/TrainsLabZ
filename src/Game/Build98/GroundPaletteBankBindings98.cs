using System.Text;
using OpenTK.Graphics.OpenGL4;

namespace TrainzLab.Engine;

internal static class GroundPaletteBankBindings98
{
    private const int OriginalBanks = 2;
    // The shared fragment program uses units 0–14, including Highland's two PBR maps.
    private const int FirstAdditionalUnit = 15;
    private const int EncodedBanks = byte.MaxValue + 1;
    private const string Declarations = "/* GROUND_EXTENT_BANK_DECLARATIONS_98 */";
    private const string Cases = "/* GROUND_EXTENT_BANK_CASES_98 */";

    internal static int Capacity(int fragmentUnits, int combinedUnits)
    {
        int units = Math.Min(fragmentUnits, combinedUnits);
        if (units < FirstAdditionalUnit)
            throw new NotSupportedException($"The scene shader needs {FirstAdditionalUnit} texture units; this graphics context exposes {units}.");
        return Math.Min(EncodedBanks, OriginalBanks + units - FirstAdditionalUnit);
    }

    internal static int Capacity() => Capacity(GL.GetInteger(GetPName.MaxTextureImageUnits),
        GL.GetInteger(GetPName.MaxCombinedTextureImageUnits));

    internal static void RequireCapacity(int requested, int capacity)
    {
        if (requested > capacity)
            throw new NotSupportedException($"This terrain uses {requested} distinct texture extents; this graphics context can draw {capacity} together. Installed source textures are retained.");
    }

    internal static int MaximumExtent() => GL.GetInteger(GetPName.MaxTextureSize);

    internal static void RequireTextureExtent(int width, int height, int maximum)
    {
        if (width > maximum || height > maximum)
            throw new NotSupportedException($"The terrain needs a {width}x{height} texture; this graphics context supports up to {maximum} pixels per side.");
    }

    internal static TextureUnit Unit(int bank) => bank switch
    {
        0 => TextureUnit.Texture1,
        1 => TextureUnit.Texture11,
        _ => TextureUnit.Texture0 + (FirstAdditionalUnit + bank - OriginalBanks),
    };

    internal static string Sampler(int bank) => bank switch
    {
        0 => "uGroundArray",
        1 => "uGroundExtraPalette98",
        _ => FormattableString.Invariant($"uGroundExtentBank98_{bank}"),
    };

    internal static string ExpandFragment(string source, int banks)
    {
        var declarations = new StringBuilder();
        var cases = new StringBuilder();
        for (int bank = OriginalBanks; bank < banks; bank++)
        {
            string sampler = Sampler(bank);
            declarations.AppendLine($"uniform sampler2DArray {sampler};");
            cases.AppendLine(FormattableString.Invariant(
                $"    if (entry.b == {bank}) return textureGrad({sampler}, coords, dx, dy).rgb;"));
        }
        return source.Replace(Declarations, declarations.ToString(), StringComparison.Ordinal)
            .Replace(Cases, cases.ToString(), StringComparison.Ordinal);
    }
}
