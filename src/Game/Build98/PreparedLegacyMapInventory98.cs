using System.Text.Json;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal static class PreparedLegacyMapInventory98
{
    internal sealed record Map(SurveyorNativeKuid Key, string Name, long Bytes, DateTime PreparedUtc,
        IReadOnlyDictionary<SurveyorNativeKuid, SurveyorNativeKuid> References);

    internal static IReadOnlyList<Map> Read(string userData)
    {
        string inbox = Path.Combine(userData, "editing", "native-map-inbox");
        if (!Directory.Exists(inbox)) return [];
        UserSessionRegistry93.NoLinks(inbox);
        var maps = new List<Map>();
        foreach (string dir in Directory.EnumerateDirectories(inbox).Order(StringComparer.Ordinal))
        {
            if (!IsHash(Path.GetFileName(dir))) continue;
            try { maps.Add(ReadMap(dir)); }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or
                InvalidOperationException or KeyNotFoundException or FormatException or OverflowException)
            {
                Console.Error.WriteLine($"Legacy map preparation {Path.GetFileName(dir)}: {error.Message}");
            }
        }
        // A later source can use the same KUID. Do not choose between divergent captures implicitly.
        return maps.GroupBy(map => map.Key).Where(group => group.Count() == 1).Select(group => group.Single()).ToArray();
    }

    private static Map ReadMap(string directory)
    {
        UserSessionRegistry93.NoLinks(directory);
        string receipt = Path.Combine(directory, "receipt.json");
        UserSessionRegistry93.NoLinks(receipt);
        using var stream = File.OpenRead(receipt);
        if (PreparedLegacyMapImports98.ReadReceipt(stream, CancellationToken.None) is not { } package ||
            package.Digest != Path.GetFileName(directory))
            throw new InvalidDataException("The preparation receipt has a different source identity.");
        PreparedLegacyMapImports98.VerifyStored(directory, package);
        return new(package.Key, package.Name, package.Source.Sum(pin => (long)pin.Length),
            File.GetLastWriteTimeUtc(receipt), package.References);
    }

    private static bool IsHash(string? value) => value is { Length: 64 } &&
        value.All(character => character is >= '0' and <= '9' or >= 'a' and <= 'f');
}
