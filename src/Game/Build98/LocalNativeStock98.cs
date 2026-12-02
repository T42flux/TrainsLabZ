using System.Text.Json;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.TrainAuthoring;

/// <summary>Local original vehicle frames paired with exact installed vehicle resources.</summary>
internal static class LocalNativeStock98
{
    private const string Store = "UserData/local/stock";
    private const string Schema = "trainzlab-local-native-stock/1";

    internal static IReadOnlyList<NativeTrainStockSource93> Load(string assets, string? state)
    {
        if (state is null) return Array.Empty<NativeTrainStockSource93>();
        string root = PlayerDataLayout98.StatePath(state, Store);
        if (!Directory.Exists(root)) return Array.Empty<NativeTrainStockSource93>();
        try { return LoadStore(assets, root); }
        catch (Exception error) when (ImportError(error))
        {
            Console.Error.WriteLine($"Local stock registry: {error.Message}");
            return Array.Empty<NativeTrainStockSource93>();
        }
    }

    private static IReadOnlyList<NativeTrainStockSource93> LoadStore(string assets, string root)
    {
        UserSessionRegistry93.NoLinks(root);
        string[] receipts = Directory.GetFiles(root, "*.json");
        if (receipts.Length == 0) return Array.Empty<NativeTrainStockSource93>();
        Array.Sort(receipts, StringComparer.Ordinal);
        using var shapes = ReadShapes98(assets);
        var profiles = shapes.RootElement.GetProperty("profiles");
        var result = new List<NativeTrainStockSource93>();
        foreach (string receipt in receipts)
        {
            try
            {
                var source = Read(root, receipt);
                ValidateModel98(profiles, source);
                result.Add(source);
            }
            catch (Exception error) when (ImportError(error))
            {
                Console.Error.WriteLine($"Local stock {Path.GetFileName(receipt)}: {error.Message}");
            }
        }
        return result;
    }

    internal static bool Authenticates(string? state, NativeTrainStockSource93 candidate)
    {
        if (state is null || candidate.Session || candidate.LocalSelection98 is not { } selection) return false;
        string hash = NativeTrainAuthoringBank93.Hash(candidate.NativeBytes);
        try
        {
            string root = PlayerDataLayout98.StatePath(state, Store);
            var current = Read(root, Path.Combine(root, ReceiptName(hash, selection.Train, selection.Ordinal)));
            return current.LocalSelection98 == selection && current.InstalledMember == candidate.InstalledMember &&
                current.NativeBytes.AsSpan().SequenceEqual(candidate.NativeBytes);
        }
        catch (Exception error) when (ImportError(error))
        {
            return false;
        }
    }

    private static JsonDocument ReadShapes98(string assets) => JsonDocument.Parse(File.ReadAllBytes(
        Path.Combine(assets, NativeTrainCarShapeSpecification.RelativePath)));

    private static string ValidateModel98(JsonElement profiles, NativeTrainStockSource93 source)
    {
        var key = source.LocalSelection98!.Value.Resource;
        string model = FormattableString.Invariant($"{key.User}:{key.Content}");
        if (!profiles.TryGetProperty(model, out var shape) ||
            !shape.TryGetProperty("nativeAssetId", out var identity) ||
            identity.GetArrayLength() != 3 || unchecked((int)identity[0].GetInt64()) != key.User ||
            identity[1].GetUInt32() != key.Content || identity[2].GetUInt32() != key.Version)
            throw new InvalidDataException("Local vehicle requires its exact installed model revision.");
        new NativeTrainStockBroker93().Admit(source);
        return model;
    }

    internal static NativeTrainStockSource93 ReadPortable98(string assets, string receipt)
    {
        var source = Read(Path.GetDirectoryName(receipt)!, receipt);
        using var shapes = ReadShapes98(assets);
        string model = ValidateModel98(shapes.RootElement.GetProperty("profiles"), source);
        using var templates = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(assets, "catalog", "quickdrive_vehicle_templates.json")));
        if (!templates.RootElement.GetProperty("templates").EnumerateArray().Any(row =>
            row.GetProperty("kuid").GetString() == model && row.GetProperty("parts").GetArrayLength() > 0))
            throw new InvalidDataException("Install the exact vehicle model and its dependencies before importing its donor.");
        return source;
    }

    private static NativeTrainStockSource93 Read(string root, string receipt)
    {
        using var document = JsonDocument.Parse(ReadBytes(receipt, 16 * 1024));
        var row = document.RootElement;
        string? hash = row.GetProperty("bankSha256").GetString();
        uint train = row.GetProperty("train").GetUInt32();
        int ordinal = row.GetProperty("ordinal").GetInt32();
        if (row.GetProperty("schema").GetString() != Schema || hash?.Length != 64 ||
            hash.Any(ch => !"0123456789abcdef".Contains(ch)) || ordinal < 0 ||
            Path.GetFileName(receipt) != ReceiptName(hash, train, ordinal))
            throw new InvalidDataException("Invalid local stock receipt identity.");
        string member = Store + "/banks/" + hash + ".trc";
        byte[] bytes = ReadBytes(Path.Combine(root, "banks", hash + ".trc"), 8 * 1024 * 1024);
        if (NativeTrainAuthoringBank93.Hash(bytes) != hash)
            throw new InvalidDataException("Local stock bank bytes differ from the receipt.");
        var resource = new SurveyorNativeKuid(row.GetProperty("content").GetUInt32(), row.GetProperty("packedUser").GetUInt32());
        return new(member, false, bytes) { LocalSelection98 = (train, ordinal, resource) };
    }

    private static string ReceiptName(string hash, uint train, int ordinal) =>
        FormattableString.Invariant($"{hash}-{train}-{ordinal}.json");

    private static byte[] ReadBytes(string path, int maxBytes)
    {
        UserSessionRegistry93.NoLinks(path);
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (stream.Length <= 0 || stream.Length > maxBytes)
            throw new InvalidDataException("Local stock member is outside its bounded extent.");
        byte[] bytes = new byte[checked((int)stream.Length)];
        stream.ReadExactly(bytes);
        return bytes;
    }

    private static bool ImportError(Exception error) => error is IOException or UnauthorizedAccessException or
        InvalidDataException or JsonException or ArgumentException or InvalidOperationException or
        NotSupportedException or KeyNotFoundException or OverflowException or FormatException;
}
