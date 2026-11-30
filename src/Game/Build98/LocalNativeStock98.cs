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
        try { return LoadStore(assets, state, root); }
        catch (Exception error) when (ImportError(error))
        {
            Console.Error.WriteLine($"Local stock registry: {error.Message}");
            return Array.Empty<NativeTrainStockSource93>();
        }
    }

    private static IReadOnlyList<NativeTrainStockSource93> LoadStore(string assets, string state, string root)
    {
        UserSessionRegistry93.NoLinks(root);
        string[] receipts = Directory.GetFiles(root, "*.json");
        if (receipts.Length == 0) return Array.Empty<NativeTrainStockSource93>();
        Array.Sort(receipts, StringComparer.Ordinal);
        using var shapes = JsonDocument.Parse(File.ReadAllBytes(
            Path.Combine(assets, NativeTrainCarShapeSpecification.RelativePath)));
        var profiles = shapes.RootElement.GetProperty("profiles");
        var result = new List<NativeTrainStockSource93>();
        foreach (string receipt in receipts)
        {
            try
            {
                var source = Read(state, receipt);
                var selection = source.LocalSelection98!.Value;
                var key = selection.Resource;
                string model = FormattableString.Invariant($"{key.User}:{key.Content}");
                if (!profiles.TryGetProperty(model, out var shape) ||
                    !shape.TryGetProperty("nativeAssetId", out var identity) ||
                    identity.GetArrayLength() != 3 ||
                    unchecked((int)identity[0].GetInt64()) != key.User ||
                    identity[1].GetUInt32() != key.Content || identity[2].GetUInt32() != key.Version)
                    throw new InvalidDataException("Local vehicle requires its exact installed model revision.");
                new NativeTrainStockBroker93().Admit(source);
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
            var current = Read(state, Path.Combine(PlayerDataLayout98.StatePath(state, Store), ReceiptName(hash, selection.Train, selection.Ordinal)));
            return current.LocalSelection98 == selection && current.InstalledMember == candidate.InstalledMember &&
                current.NativeBytes.AsSpan().SequenceEqual(candidate.NativeBytes);
        }
        catch (Exception error) when (ImportError(error))
        {
            return false;
        }
    }

    private static NativeTrainStockSource93 Read(string state, string receipt)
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
        byte[] bytes = ReadBytes(PlayerDataLayout98.StatePath(state, member), 8 * 1024 * 1024);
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
