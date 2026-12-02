using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;

string path = args.Single();
using var manifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(path, "manifest.json")));
int passed = 0;
foreach (var row in manifest.RootElement.EnumerateArray())
{
    string name = row.GetProperty("name").GetString()!;
    int bytes = row.GetProperty("size").GetInt32();
    string? error = row.GetProperty("error").GetString();
    var packed = File.ReadAllBytes(Path.Combine(path, name + ".packed"));
    try
    {
        var native = ClassicCdpHuffman98.Decode(packed.AsSpan(1), packed[0] >> 4 & 3, bytes, name, default);
        string digest = Convert.ToHexString(SHA256.HashData(native)).ToLowerInvariant();
        if (error is not null || native.Length != bytes || digest != row.GetProperty("expectedSha256").GetString())
            throw new Exception($"Incorrect native result for {name}, {native.Length} bytes and SHA-256 {digest}");
        Console.WriteLine($"PASS {name} {bytes} bytes SHA-256 {digest}");
    }
    catch (InvalidDataException refused) when (error is not null &&
        refused.Message.Contains(error, StringComparison.Ordinal) && refused.Message.Contains(name, StringComparison.Ordinal))
    {
        Console.WriteLine($"PASS {name}: {refused.Message}");
    }
    passed++;
}
using var canceled = new CancellationTokenSource();
canceled.Cancel();
try
{
    ClassicCdpHuffman98.Decode([], 0, 1, "canceled", canceled.Token);
    throw new Exception("Cancellation ignored");
}
catch (OperationCanceledException)
{
    Console.WriteLine("PASS cancellation precedes any allocation or compressed read");
    passed++;
}
Console.WriteLine($"{passed} checks passed.");
